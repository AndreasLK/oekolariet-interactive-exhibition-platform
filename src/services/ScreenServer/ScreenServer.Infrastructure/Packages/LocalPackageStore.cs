namespace ScreenServer.Infrastructure.Packages;

using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;
using ScreenServer.Domain.Exceptions;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Persists UI packages to local disk, verifies checksums, and swaps active pointers atomically.
/// </summary>
/// <remarks>
/// NON-STANDARD DECISION: Stages assets locally before activation and defers non-forced UI swaps while
/// <c>_isGuestActive</c> is <see langword="true"/> so an active visitor is never interrupted mid-game.
/// </remarks>
public sealed class LocalPackageStore : ILocalPackageStore, IDisposable
{
        /// <summary>
        /// Serializes disk staging, pointer swaps, and guest-session transitions so reads never observe half-committed packages.
        /// </summary>
        private readonly SemaphoreSlim _swapLock = new(initialCount: 1, maxCount: 1);
        private readonly PackageIntegrityVerifier _verifier;
        private readonly PackageStagingWorkspace _workspace;

        private ActivePackageSnapshot? _currentPackage;
        private string? _pendingChecksum;
        private long _activeVersion;
        private bool _isGuestActive;

        /// <summary>
        /// Initializes a new instance of <see cref="LocalPackageStore"/>.
        /// </summary>
        /// <param name="verifier">Checksum and asset integrity verifier.</param>
        /// <param name="workspace">Disk staging and verification workspace.</param>
        public LocalPackageStore(
                PackageIntegrityVerifier verifier,
                PackageStagingWorkspace workspace)
        {
                ArgumentNullException.ThrowIfNull(argument: verifier);
                ArgumentNullException.ThrowIfNull(argument: workspace);

                this._verifier = verifier;
                this._workspace = workspace;
        }

        /// <inheritdoc />
        public ActivePackageSnapshot? CurrentPackage => this._currentPackage;

        /// <inheritdoc />
        public long ActivePackageVersion => Volatile.Read(location: ref this._activeVersion);

        /// <inheritdoc />
        public bool HasPendingActivation => this._pendingChecksum is not null;

        /// <inheritdoc />
        public bool IsGuestActive => this._isGuestActive;

        /// <inheritdoc />
        public async Task InitializeFromDiskAsync(CancellationToken cancellationToken)
        {
                await this._swapLock.WaitAsync(cancellationToken: cancellationToken);

                try
                {
                        this._workspace.EnsureDirectoriesExist();
                        string pointerPath = this.GetActivePointerPath();

                        // Read the checksum pointer file first; if missing or empty, the screen boots without a package (or seeds a sample).
                        if (!File.Exists(path: pointerPath))
                        {
                                return;
                        }

                        string checksum = (await File.ReadAllTextAsync(path: pointerPath, cancellationToken: cancellationToken)).Trim();

                        if (string.IsNullOrWhiteSpace(value: checksum))
                        {
                                return;
                        }

                        // Re-verify the persisted bundle and every cached asset on boot before exposing it to the Kiosk UI.
                        ActivePackageSnapshot? loaded = await this._workspace.LoadAndVerifyAsync(
                                checksum: checksum,
                                cancellationToken: cancellationToken);

                        if (loaded is null)
                        {
                                return;
                        }

                        this._currentPackage = loaded;
                        long initialVersion = loaded.Package.SequenceVersion > 0 ? loaded.Package.SequenceVersion : 1;
                        Volatile.Write(location: ref this._activeVersion, value: initialVersion);
                }
                finally
                {
                        this._swapLock.Release();
                }
        }

        /// <inheritdoc />
        public async Task<DeployPackageResult> DeployAsync(
                ScreenBundlePackage package,
                bool force,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: package);

                // Verify canonical BundleChecksum on raw JSON before acquiring the swap lock or touching disk.
                this._verifier.VerifyBundleChecksum(package: package);
                await this._swapLock.WaitAsync(cancellationToken: cancellationToken);

                try
                {
                        this._workspace.EnsureDirectoriesExist();

                        // Enforce monotonic Last-Write-Wins versioning even if incoming sequence numbers are 0 or stale.
                        long nextVersion = Math.Max(val1: this.ActivePackageVersion + 1, val2: package.SequenceVersion);
                        ScreenBundlePackage versionedPackage = package with
                        {
                                SequenceVersion = nextVersion,
                                DeployedAtUtc = DateTimeOffset.UtcNow
                        };

                        // Stage and verify all assets before deciding whether to activate immediately or defer.
                        await this._workspace.StageAndCommitDirectoryAsync(
                                package: versionedPackage,
                                cancellationToken: cancellationToken);

                        // Never interrupt an active guest mid-game unless Force=true is explicitly set.
                        if (this._isGuestActive && !force)
                        {
                                this._pendingChecksum = versionedPackage.BundleChecksum;
                                return new DeployPackageResult(
                                        Succeeded: true,
                                        ActivatedImmediately: false,
                                        PackageVersion: nextVersion,
                                        BundleChecksum: versionedPackage.BundleChecksum,
                                        Message: "Package verified and staged; activation deferred until guest session ends.");
                        }

                        ActivePackageSnapshot snapshot = await this.ActivateChecksumAsync(
                                checksum: versionedPackage.BundleChecksum,
                                cancellationToken: cancellationToken);

                        return new DeployPackageResult(
                                Succeeded: true,
                                ActivatedImmediately: true,
                                PackageVersion: snapshot.Package.SequenceVersion,
                                BundleChecksum: snapshot.Package.BundleChecksum,
                                Message: "Package verified, stored locally, and activated.");
                }
                finally
                {
                        this._swapLock.Release();
                }
        }

        /// <inheritdoc />
        public async Task SetGuestActiveAsync(bool isGuestActive, CancellationToken cancellationToken)
        {
                await this._swapLock.WaitAsync(cancellationToken: cancellationToken);

                try
                {
                        this._isGuestActive = isGuestActive;

                        // As soon as the guest finishes and the kiosk returns to idle, activate the latest staged pending bundle.
                        if (!isGuestActive && this._pendingChecksum is not null)
                        {
                                string pending = this._pendingChecksum;
                                this._pendingChecksum = null;
                                await this.ActivateChecksumAsync(checksum: pending, cancellationToken: cancellationToken);
                        }
                }
                finally
                {
                        this._swapLock.Release();
                }
        }

        /// <inheritdoc />
        public (string FilePath, string ContentType)? TryGetActiveAssetFile(Guid imageId)
        {
                ActivePackageSnapshot? snapshot = this._currentPackage;

                if (snapshot is null)
                {
                        return null;
                }

                ScreenBundleAsset? asset = snapshot.Package.Assets.FirstOrDefault(predicate: item => item.ImageId == imageId);

                if (asset is null)
                {
                        return null;
                }

                string assetPath = Path.Combine(
                        path1: this._workspace.GetPackageDirectory(checksum: snapshot.Package.BundleChecksum),
                        path2: ScreenServerConstants.ASSETS_DIRECTORY_NAME,
                        path3: $"{imageId:D}.bin");

                return File.Exists(path: assetPath) ? (assetPath, asset.ContentType) : null;
        }

        /// <summary>
        /// Disposes internal synchronization primitives.
        /// </summary>
        public void Dispose()
        {
                this._swapLock.Dispose();
        }

        /// <summary>
        /// Re-verifies a staged bundle and atomically flips <c>active-package.txt</c> and in-memory state to make it live.
        /// </summary>
        /// <param name="checksum">Checksum folder name of the staged bundle to activate.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The activated snapshot with locally rewritten asset URLs.</returns>
        /// <exception cref="PackageIntegrityException">Thrown when the staged bundle is missing or fails verification.</exception>
        private async Task<ActivePackageSnapshot> ActivateChecksumAsync(
                string checksum,
                CancellationToken cancellationToken)
        {
                ActivePackageSnapshot? snapshot = await this._workspace.LoadAndVerifyAsync(
                        checksum: checksum,
                        cancellationToken: cancellationToken);

                if (snapshot is null)
                {
                        throw new PackageIntegrityException(
                                message: $"Staged package '{checksum}' could not be loaded or failed verification.");
                }

                string tempPointer = Path.Combine(path1: this._workspace.GetDataRoot(), path2: ScreenServerConstants.ACTIVE_POINTER_TEMP_FILE_NAME);
                string activePointer = this.GetActivePointerPath();

                // Write to a temp pointer and overwrite atomically so a mid-write crash never leaves a truncated checksum file.
                await File.WriteAllTextAsync(path: tempPointer, contents: checksum, cancellationToken: cancellationToken);
                File.Move(sourceFileName: tempPointer, destFileName: activePointer, overwrite: true);

                // Publish the new version with Volatile.Write so Kiosk status polling immediately observes the bump.
                this._pendingChecksum = null;
                this._currentPackage = snapshot;
                Volatile.Write(location: ref this._activeVersion, value: snapshot.Package.SequenceVersion);
                return snapshot;
        }

        /// <summary>
        /// Resolves the path to the active package checksum pointer file on disk.
        /// </summary>
        /// <returns>The full path to <c>active-package.txt</c>.</returns>
        private string GetActivePointerPath() =>
                Path.Combine(path1: this._workspace.GetDataRoot(), path2: ScreenServerConstants.ACTIVE_POINTER_FILE_NAME);
}


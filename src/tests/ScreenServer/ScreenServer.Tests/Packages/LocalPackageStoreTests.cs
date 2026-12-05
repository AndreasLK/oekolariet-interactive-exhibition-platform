namespace ScreenServer.Tests.Packages;

using Microsoft.Extensions.Logging.Abstractions;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Entities;
using ScreenServer.Domain.Exceptions;
using ScreenServer.Facade.Dtos;
using ScreenServer.Infrastructure.Packages;
using MsOptions = Microsoft.Extensions.Options.Options;

/// <summary>
/// Verifies atomic package staging, integrity checks, reboot persistence, and deferred activation.
/// </summary>
public sealed class LocalPackageStoreTests : IDisposable
{
        private readonly string _tempDirectory = Path.Combine(
                path1: Path.GetTempPath(),
                path2: $"screen-server-tests-{Guid.NewGuid():N}");

        private readonly PackageIntegrityVerifier _verifier = new();
        private readonly DevSeedPackageLoader _seedLoader;

        /// <summary>
        /// Initializes a new instance of <see cref="LocalPackageStoreTests"/>.
        /// </summary>
        public LocalPackageStoreTests()
        {
                this._seedLoader = new DevSeedPackageLoader(verifier: this._verifier);
        }

        /// <summary>
        /// Verifies that a valid package is staged, verified, rewritten for local assets, and survives a host restart.
        /// </summary>
        [Fact]
        public async Task DeployAsync_ValidPackage_PersistsAndReloadsOnRestartAsync()
        {
                using LocalPackageStore store = this.CreateStore();
                ScreenBundlePackage sample = this._seedLoader.CreateSamplePackage();

                DeployPackageResult result = await store.DeployAsync(
                        package: sample,
                        force: true,
                        cancellationToken: CancellationToken.None);

                Assert.True(condition: result.Succeeded);
                Assert.True(condition: result.ActivatedImmediately);
                Assert.NotNull(@object: store.CurrentPackage);
                Assert.Contains(
                        expectedSubstring: "/api/screen/assets/",
                        actualString: store.CurrentPackage!.ResolvedImplementationJson,
                        comparisonType: StringComparison.Ordinal);

                // Re-create store against the same directory to verify reboot recovery without upstream access.
                using LocalPackageStore restartedStore = this.CreateStore();
                await restartedStore.InitializeFromDiskAsync(cancellationToken: CancellationToken.None);

                Assert.NotNull(@object: restartedStore.CurrentPackage);
                Assert.Equal(
                        expected: sample.BundleChecksum,
                        actual: restartedStore.CurrentPackage!.Package.BundleChecksum);
                Assert.NotNull(@object: restartedStore.TryGetActiveAssetFile(imageId: sample.Assets[0].ImageId));
        }

        /// <summary>
        /// Verifies that a checksum-tampered package is rejected and leaves the active package untouched.
        /// </summary>
        [Fact]
        public async Task DeployAsync_InvalidChecksum_ThrowsAndPreservesActivePackageAsync()
        {
                using LocalPackageStore store = this.CreateStore();
                ScreenBundlePackage valid = this._seedLoader.CreateSamplePackage();
                await store.DeployAsync(package: valid, force: true, cancellationToken: CancellationToken.None);

                ScreenBundlePackage tampered = valid with { BundleChecksum = new string(c: '0', count: 64) };

                await Assert.ThrowsAsync<PackageIntegrityException>(testCode: () =>
                        store.DeployAsync(package: tampered, force: true, cancellationToken: CancellationToken.None));

                Assert.Equal(expected: valid.BundleChecksum, actual: store.CurrentPackage!.Package.BundleChecksum);
        }

        /// <summary>
        /// Verifies that non-forced updates defer while a guest is active and activate as soon as the guest finishes.
        /// </summary>
        [Fact]
        public async Task DeployAsync_GuestActiveNonForced_DefersUntilGuestIdleAsync()
        {
                using LocalPackageStore store = this.CreateStore();
                ScreenBundlePackage initial = this._seedLoader.CreateSamplePackage();
                await store.DeployAsync(package: initial, force: true, cancellationToken: CancellationToken.None);

                await store.SetGuestActiveAsync(isGuestActive: true, cancellationToken: CancellationToken.None);

                // Modify the bundle JSON and re-compute its canonical checksum so it simulates a valid newer Screen Manager push.
                ScreenBundlePackage updatedUnsigned = initial with
                {
                        ImplementationJson = initial.ImplementationJson.Replace(
                                oldValue: "Oekolariet Interactive Quiz",
                                newValue: "Updated Exhibition Quiz",
                                comparisonType: StringComparison.Ordinal)
                };
                ScreenBundlePackage updated = updatedUnsigned with
                {
                        BundleChecksum = this._verifier.ComputeBundleChecksum(package: updatedUnsigned)
                };

                DeployPackageResult deferred = await store.DeployAsync(
                        package: updated,
                        force: false,
                        cancellationToken: CancellationToken.None);

                Assert.True(condition: deferred.Succeeded);
                Assert.False(condition: deferred.ActivatedImmediately);
                Assert.True(condition: store.HasPendingActivation);
                Assert.Equal(expected: initial.BundleChecksum, actual: store.CurrentPackage!.Package.BundleChecksum);

                await store.SetGuestActiveAsync(isGuestActive: false, cancellationToken: CancellationToken.None);

                Assert.False(condition: store.HasPendingActivation);
                Assert.Equal(expected: updated.BundleChecksum, actual: store.CurrentPackage!.Package.BundleChecksum);
        }

        /// <summary>
        /// Cleans up temporary test directories.
        /// </summary>
        public void Dispose()
        {
                if (Directory.Exists(path: this._tempDirectory))
                {
                        Directory.Delete(path: this._tempDirectory, recursive: true);
                }
        }

        /// <summary>
        /// Creates a <see cref="LocalPackageStore"/> rooted at the test's isolated temporary directory.
        /// </summary>
        /// <returns>A configured <see cref="LocalPackageStore"/> instance.</returns>
        private LocalPackageStore CreateStore()
        {
                var options = MsOptions.Create(options: new ScreenServerOptions
                {
                        DataDirectory = this._tempDirectory
                });

                IScreenAssetClient inlineAssetClient = new InlineOnlyAssetClient();
                PackageStagingWorkspace workspace = new(
                        options: options,
                        verifier: this._verifier,
                        rewriter: new PackageDocumentRewriter(),
                        assetClient: inlineAssetClient,
                        logger: NullLogger<PackageStagingWorkspace>.Instance);
                return new LocalPackageStore(
                        verifier: this._verifier,
                        workspace: workspace);
        }

        /// <summary>
        /// Test asset client that decodes <see cref="ScreenBundleAsset.InlineBase64Content"/> directly without HTTP calls.
        /// </summary>
        private sealed class InlineOnlyAssetClient : IScreenAssetClient
        {
                /// <inheritdoc />
                public async Task DownloadAssetToFileAsync(
                        ScreenBundleAsset asset,
                        string destinationFilePath,
                        CancellationToken cancellationToken)
                {
                        byte[] bytes = Convert.FromBase64String(s: asset.InlineBase64Content ?? string.Empty);
                        await File.WriteAllBytesAsync(
                                path: destinationFilePath,
                                bytes: bytes,
                                cancellationToken: cancellationToken);
                }
        }
}

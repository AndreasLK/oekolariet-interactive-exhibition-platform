namespace ScreenServer.Infrastructure.Packages;

using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;
using ScreenServer.Domain.Exceptions;

/// <summary>
/// Handles disk staging, asset verification, and verified loading of persisted package directories.
/// </summary>
public sealed class PackageStagingWorkspace
{
        private static readonly JsonSerializerOptions JSON_OPTIONS = new(defaults: JsonSerializerDefaults.Web)
        {
                WriteIndented = true
        };

        private readonly IOptions<ScreenServerOptions> _options;
        private readonly PackageIntegrityVerifier _verifier;
        private readonly PackageDocumentRewriter _rewriter;
        private readonly IScreenAssetClient _assetClient;
        private readonly ILogger<PackageStagingWorkspace> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="PackageStagingWorkspace"/>.
        /// </summary>
        /// <param name="options">Screen Server configuration options.</param>
        /// <param name="verifier">Checksum and asset integrity verifier.</param>
        /// <param name="rewriter">Local asset URL rewriter.</param>
        /// <param name="assetClient">Upstream/inline asset downloader.</param>
        /// <param name="logger">Structured logger.</param>
        public PackageStagingWorkspace(
                IOptions<ScreenServerOptions> options,
                PackageIntegrityVerifier verifier,
                PackageDocumentRewriter rewriter,
                IScreenAssetClient assetClient,
                ILogger<PackageStagingWorkspace> logger)
        {
                ArgumentNullException.ThrowIfNull(argument: options);
                ArgumentNullException.ThrowIfNull(argument: verifier);
                ArgumentNullException.ThrowIfNull(argument: rewriter);
                ArgumentNullException.ThrowIfNull(argument: assetClient);
                ArgumentNullException.ThrowIfNull(argument: logger);

                this._options = options;
                this._verifier = verifier;
                this._rewriter = rewriter;
                this._assetClient = assetClient;
                this._logger = logger;
        }

        /// <summary>
        /// Ensures root, packages, and staging directories exist on disk.
        /// </summary>
        public void EnsureDirectoriesExist()
        {
                string root = this.GetDataRoot();
                Directory.CreateDirectory(path: root);
                Directory.CreateDirectory(path: Path.Combine(path1: root, path2: ScreenServerConstants.PACKAGES_DIRECTORY_NAME));
                Directory.CreateDirectory(path: Path.Combine(path1: root, path2: ScreenServerConstants.STAGING_DIRECTORY_NAME));
        }

        /// <summary>
        /// Downloads and verifies all assets in a temp directory, then moves the committed bundle into <c>packages/{checksum}</c>.
        /// </summary>
        /// <param name="package">The versioned raw package to stage.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous staging operation.</returns>
        public async Task StageAndCommitDirectoryAsync(ScreenBundlePackage package, CancellationToken cancellationToken)
        {
                // Stage into a unique temporary folder so partial downloads or re-deployments never corrupt the active package.
                string checksum = package.BundleChecksum;
                string stagingDir = Path.Combine(
                        path1: this.GetDataRoot(),
                        path2: ScreenServerConstants.STAGING_DIRECTORY_NAME,
                        path3: $"{checksum}-{Guid.NewGuid():N}");
                string stagingAssetsDir = Path.Combine(path1: stagingDir, path2: ScreenServerConstants.ASSETS_DIRECTORY_NAME);
                Directory.CreateDirectory(path: stagingAssetsDir);

                try
                {
                        foreach (ScreenBundleAsset asset in package.Assets)
                        {
                                // Download each asset then immediately verify its size and SHA-256 before moving on.
                                string stagedAssetPath = Path.Combine(path1: stagingAssetsDir, path2: $"{asset.ImageId:D}.bin");
                                await this._assetClient.DownloadAssetToFileAsync(
                                        asset: asset,
                                        destinationFilePath: stagedAssetPath,
                                        cancellationToken: cancellationToken);
                                await this._verifier.VerifyAssetFileAsync(
                                        filePath: stagedAssetPath,
                                        asset: asset,
                                        cancellationToken: cancellationToken);
                        }

                        // Persist raw verified JSON separately from rewritten projection so reboot checks stay exact.
                        string rawJson = JsonSerializer.Serialize(value: package, options: JSON_OPTIONS);
                        await File.WriteAllTextAsync(
                                path: Path.Combine(path1: stagingDir, path2: ScreenServerConstants.RAW_BUNDLE_FILE_NAME),
                                contents: rawJson,
                                cancellationToken: cancellationToken);

                        // Also persist the pre-rewritten projection for inspection/debugging, then swap the staged folder into packages/{checksum}.
                        ActivePackageSnapshot resolvedSnapshot = this._rewriter.CreateResolvedSnapshot(package: package);
                        string resolvedJson = JsonSerializer.Serialize(value: resolvedSnapshot, options: JSON_OPTIONS);
                        await File.WriteAllTextAsync(
                                path: Path.Combine(path1: stagingDir, path2: ScreenServerConstants.RESOLVED_BUNDLE_FILE_NAME),
                                contents: resolvedJson,
                                cancellationToken: cancellationToken);

                        string finalDir = this.GetPackageDirectory(checksum: checksum);

                        if (Directory.Exists(path: finalDir))
                        {
                                Directory.Delete(path: finalDir, recursive: true);
                        }

                        Directory.Move(sourceDirName: stagingDir, destDirName: finalDir);
                }
                catch
                {
                        // Clean up abandoned staging files on any download, verification, or I/O failure.
                        if (Directory.Exists(path: stagingDir))
                        {
                                Directory.Delete(path: stagingDir, recursive: true);
                        }

                        throw;
                }
        }

        /// <summary>
        /// Loads and re-verifies a persisted bundle directory from disk.
        /// </summary>
        /// <param name="checksum">Target bundle checksum folder.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The verified <see cref="ActivePackageSnapshot"/> if valid; otherwise null.</returns>
        public async Task<ActivePackageSnapshot?> LoadAndVerifyAsync(string checksum, CancellationToken cancellationToken)
        {
                string packageDir = this.GetPackageDirectory(checksum: checksum);
                string rawPath = Path.Combine(path1: packageDir, path2: ScreenServerConstants.RAW_BUNDLE_FILE_NAME);

                if (!File.Exists(path: rawPath))
                {
                        return null;
                }

                try
                {
                        string rawJson = await File.ReadAllTextAsync(path: rawPath, cancellationToken: cancellationToken);
                        ScreenBundlePackage? package = JsonSerializer.Deserialize<ScreenBundlePackage>(json: rawJson, options: JSON_OPTIONS);

                        if (package is null)
                        {
                                return null;
                        }

                        // Re-verify both the raw bundle checksum and every cached asset binary on disk to detect tampering or disk corruption.
                        this._verifier.VerifyBundleChecksum(package: package);

                        foreach (ScreenBundleAsset asset in package.Assets)
                        {
                                string assetPath = Path.Combine(
                                        path1: packageDir,
                                        path2: ScreenServerConstants.ASSETS_DIRECTORY_NAME,
                                        path3: $"{asset.ImageId:D}.bin");
                                await this._verifier.VerifyAssetFileAsync(
                                        filePath: assetPath,
                                        asset: asset,
                                        cancellationToken: cancellationToken);
                        }

                        return this._rewriter.CreateResolvedSnapshot(package: package);
                }
                catch (Exception ex) when (ex is PackageIntegrityException or JsonException)
                {
                        this._logger.LogWarning(
                                exception: ex,
                                message: "Persisted package '{Checksum}' failed integrity check during load.",
                                checksum);
                        return null;
                }
        }

        /// <summary>
        /// Resolves the root data directory path.
        /// </summary>
        /// <returns>The absolute data root directory path.</returns>
        public string GetDataRoot() => Path.GetFullPath(path: this._options.Value.DataDirectory);

        /// <summary>
        /// Resolves the directory path for a committed bundle checksum.
        /// </summary>
        /// <param name="checksum">Bundle checksum.</param>
        /// <returns>The absolute bundle directory path.</returns>
        public string GetPackageDirectory(string checksum) =>
                Path.Combine(path1: this.GetDataRoot(), path2: ScreenServerConstants.PACKAGES_DIRECTORY_NAME, path3: checksum);
}


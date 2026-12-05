namespace ScreenServer.Infrastructure.Packages;

using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Assets.Responses;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;
using ScreenServer.Domain.Exceptions;

/// <summary>
/// Fetches allowlisted image binaries via <see cref="IScreenManagerClient.GetScreenAssetAsync"/>
/// or decodes inline base64 assets for standalone/seed packages.
/// </summary>
public sealed class ScreenAssetClient : IScreenAssetClient
{
        private readonly IScreenManagerClient _screenManagerClient;
        private readonly IScreenIdentityStore _identityStore;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenAssetClient"/>.
        /// </summary>
        /// <param name="screenManagerClient">Typed Screen Manager SDK client configured with Reverse Proxy + bearer auth.</param>
        /// <param name="identityStore">Persisted Screen Manager identity store providing the enrolled ScreenId.</param>
        public ScreenAssetClient(
                IScreenManagerClient screenManagerClient,
                IScreenIdentityStore identityStore)
        {
                ArgumentNullException.ThrowIfNull(argument: screenManagerClient);
                ArgumentNullException.ThrowIfNull(argument: identityStore);

                this._screenManagerClient = screenManagerClient;
                this._identityStore = identityStore;
        }

        /// <inheritdoc />
        public async Task DownloadAssetToFileAsync(
                ScreenBundleAsset asset,
                string destinationFilePath,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: asset);
                ArgumentException.ThrowIfNullOrWhiteSpace(argument: destinationFilePath);

                // Guard disk capacity up front before buffering base64 or streaming from Screen Manager.
                if (asset.SizeBytes > ScreenServerConstants.MAX_ASSET_SIZE_BYTES)
                {
                        throw new PackageIntegrityException(
                                message: $"Asset '{asset.ImageId}' exceeds max allowed size of {ScreenServerConstants.MAX_ASSET_SIZE_BYTES} bytes.");
                }

                // Standalone/seed packages can embed inline base64 bytes so they work without upstream Content Service.
                if (!string.IsNullOrWhiteSpace(value: asset.InlineBase64Content))
                {
                        byte[] decodedBytes = Convert.FromBase64String(s: asset.InlineBase64Content);
                        await File.WriteAllBytesAsync(
                                path: destinationFilePath,
                                bytes: decodedBytes,
                                cancellationToken: cancellationToken);
                        return;
                }

                // External assets are fetched through ScreenManagerService (never ContentService directly) using this node's ScreenId.
                ScreenManagerIdentity? identity = await this._identityStore.LoadAsync(cancellationToken: cancellationToken);

                if (identity is null)
                {
                        throw new InvalidOperationException(
                                message: "Cannot download assets from Screen Manager before the screen is enrolled.");
                }

                await using ScreenAssetResponse response = await this._screenManagerClient.GetScreenAssetAsync(
                        screenId: identity.ScreenId,
                        imageId: asset.ImageId,
                        cancellationToken: cancellationToken);

                await using FileStream fileStream = new(
                        path: destinationFilePath,
                        mode: FileMode.Create,
                        access: FileAccess.Write,
                        share: FileShare.None);

                await response.Content.CopyToAsync(destination: fileStream, cancellationToken: cancellationToken);
                await fileStream.FlushAsync(cancellationToken: cancellationToken);
        }
}

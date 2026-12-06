namespace ScreenServer.Application.Interfaces.Packages;

using ScreenServer.Domain.Entities;

/// <summary>
/// Downloads or materializes bundle image assets into a local staging path.
/// </summary>
public interface IScreenAssetClient
{
        /// <summary>
        /// Materializes the specified asset binary into <paramref name="destinationFilePath"/>.
        /// </summary>
        /// <param name="asset">Asset metadata (including optional inline base64 payload).</param>
        /// <param name="destinationFilePath">Target file path inside the staging directory.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous download or write operation.</returns>
        public Task DownloadAssetToFileAsync(
                ScreenBundleAsset asset,
                string destinationFilePath,
                CancellationToken cancellationToken);
}


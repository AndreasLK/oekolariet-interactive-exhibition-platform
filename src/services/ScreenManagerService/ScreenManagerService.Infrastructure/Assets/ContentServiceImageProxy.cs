using ContentService.Sdk.Clients;
using ContentService.Sdk.Models;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Models;

namespace ScreenManagerService.Infrastructure.Assets;

/// <summary>
/// Streams image binaries directly from ContentService using <see cref="IContentServiceImageClient"/>.
/// </summary>
/// <remarks>
/// Non-standard asset proxying: ScreenManagerService streams image binaries through <see cref="ContentServiceImageProxy"/>
/// using <c>ContentService.Sdk</c> instead of issuing pre-signed URLs or allowing exhibition screens to call ContentService directly.
/// <para>
/// What we gain (Pros): Screens authenticate with one token against ScreenManagerService, per-screen allowlists in
/// <c>ScreenAllowedAssets</c> are enforced centrally, ContentService stays unexposed to public/kiosk subnets, and
/// non-buffered streaming avoids Large Object Heap (LOH) allocations for large assets.
/// What we lose (Cons): Image bytes hop through ScreenManagerService, adding one intra-cluster network hop and requiring
/// callers to deterministically dispose <see cref="ProxiedImageStream"/> so the upstream HTTP response is released.
/// </para>
/// </remarks>
public sealed class ContentServiceImageProxy : IContentImageProxy
{
        /// <summary>Typed ContentService SDK client used to open unbuffered upstream image streams.</summary>
        private readonly IContentServiceImageClient _imageClient;

        /// <summary>
        /// Initializes a new instance of <see cref="ContentServiceImageProxy"/>.
        /// </summary>
        /// <param name="imageClient">The ContentService SDK image client registered via <c>AddContentServiceSdk</c>.</param>
        public ContentServiceImageProxy(IContentServiceImageClient imageClient)
        {
                this._imageClient = imageClient;
        }

        /// <summary>
        /// Opens a live, non-buffered download stream for <paramref name="imageId"/> from ContentService.
        /// </summary>
        /// <remarks>
        /// Does not validate the per-screen allowlist itself; callers are expected to verify authorization via
        /// <c>IScreenAllowedAssetRepository</c> before invoking this proxy.
        /// </remarks>
        /// <param name="imageId">The ContentService image identifier to fetch.</param>
        /// <param name="cancellationToken">Token used to cancel the upstream HTTP request before headers arrive.</param>
        /// <returns>
        /// A disposable <see cref="ProxiedImageStream"/> wrapping the live upstream response stream and metadata.
        /// </returns>
        /// <exception cref="HttpRequestException">Thrown when ContentService is unreachable or returns a transport failure.</exception>
        /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
        public async Task<ProxiedImageStream> OpenImageStreamAsync(
                Guid imageId,
                CancellationToken cancellationToken = default)
        {
                // Do not wrap `download` in a `using` block here: ownership is transferred into ProxiedImageStream
                // so the underlying HttpResponseMessage and network socket stay open while ASP.NET Core streams bytes to the screen.
                ContentImageDownloadResponse download = await this._imageClient.DownloadImageAsync(
                        imageId: imageId,
                        cancellationToken: cancellationToken);

                // Fall back to application/octet-stream if ContentService omits Content-Type so ASP.NET Core FileStreamResult
                // always receives a valid non-null media type header.
                return new ProxiedImageStream(
                        content: download.Content,
                        contentType: download.ContentType ?? "application/octet-stream",
                        fileName: download.FileName,
                        contentLength: download.ContentLength,
                        upstreamOwner: download);
        }
}

namespace ScreenManagerService.Sdk.Models.Assets.Responses;

/// <summary>
/// Disposable wrapper for a streamed image asset downloaded from <c>GET /api/v1/screens/{id}/assets/{imageId}</c>.
/// </summary>
/// <remarks>
/// Owns the underlying <see cref="HttpResponseMessage"/> so the HTTP connection and response stream remain alive while
/// the caller reads <see cref="Content"/> and are deterministically released on disposal.
/// </remarks>
public sealed class ScreenAssetResponse : IDisposable, IAsyncDisposable
{
        private readonly HttpResponseMessage _response;
        private bool _isDisposed;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenAssetResponse"/>.
        /// </summary>
        /// <param name="response">The successful <see cref="HttpResponseMessage"/> owning the network stream.</param>
        /// <param name="content">The readable asset stream.</param>
        /// <param name="contentType">The optional MIME content type reported by the server.</param>
        /// <param name="contentLength">The optional content length in bytes reported by the server.</param>
        public ScreenAssetResponse(
                HttpResponseMessage response,
                Stream content,
                string? contentType,
                long? contentLength)
        {
                ArgumentNullException.ThrowIfNull(argument: response);
                ArgumentNullException.ThrowIfNull(argument: content);

                this._response = response;
                this.Content = content;
                this.ContentType = contentType;
                this.ContentLength = contentLength;
        }

        /// <summary>Gets the readable image byte stream.</summary>
        public Stream Content { get; }

        /// <summary>Gets the MIME media type returned by <c>ScreenManagerService</c>, if present.</summary>
        public string? ContentType { get; }

        /// <summary>Gets the content length in bytes returned by <c>ScreenManagerService</c>, if present.</summary>
        public long? ContentLength { get; }

        /// <inheritdoc/>
        public void Dispose()
        {
                if (this._isDisposed)
                {
                        return;
                }

                this._isDisposed = true;
                this.Content.Dispose();
                this._response.Dispose();
        }

        /// <inheritdoc/>
        public async ValueTask DisposeAsync()
        {
                if (this._isDisposed)
                {
                        return;
                }

                this._isDisposed = true;
                await this.Content.DisposeAsync().ConfigureAwait(continueOnCapturedContext: false);
                this._response.Dispose();
        }
}


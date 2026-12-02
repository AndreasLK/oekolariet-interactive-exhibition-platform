namespace ScreenManagerService.Application.Models;

/// <summary>
/// Represents a live, non-buffered image stream proxied from ContentService.
/// </summary>
/// <remarks>
/// Non-standard stream ownership transfer: Wraps the ContentService network <see cref="Stream"/> together with the
/// underlying HTTP response/SDK owner (<c>_upstreamOwner</c> / <c>_asyncUpstreamOwner</c>) instead of buffering image bytes into memory.
/// <para>
/// What we gain (Pros): Constant low memory footprint when streaming large exhibition images to kiosks without Large Object Heap allocations.
/// What we lose (Cons): Callers (such as ASP.NET Core endpoints) must deterministically dispose this wrapper via <c>RegisterForDisposeAsync</c> or <c>await using</c> after the HTTP response completes, or sockets/connections will leak.
/// </para>
/// </remarks>
public sealed class ProxiedImageStream : IAsyncDisposable, IDisposable
{
        /// <summary>Optional synchronous disposable owner (e.g., upstream <c>HttpResponseMessage</c> or SDK wrapper) kept alive until streaming ends.</summary>
        private readonly IDisposable? _upstreamOwner;

        /// <summary>Optional asynchronous disposable owner preferred during <see cref="DisposeAsync"/> when supported by the upstream wrapper.</summary>
        private readonly IAsyncDisposable? _asyncUpstreamOwner;

        /// <summary>
        /// Initializes a new instance of <see cref="ProxiedImageStream"/>.
        /// </summary>
        /// <param name="content">The readable, non-buffered upstream image stream.</param>
        /// <param name="contentType">The MIME media type of the image (e.g., <c>image/png</c>).</param>
        /// <param name="fileName">Optional file name reported by ContentService headers.</param>
        /// <param name="contentLength">Optional byte length reported by ContentService headers.</param>
        /// <param name="upstreamOwner">Optional disposable upstream owner (e.g., HTTP response wrapper) whose lifetime is tied to this stream.</param>
        public ProxiedImageStream(
                Stream content,
                string contentType,
                string? fileName = null,
                long? contentLength = null,
                object? upstreamOwner = null)
        {
                this.Content = content;
                this.ContentType = contentType;
                this.FileName = fileName;
                this.ContentLength = contentLength;

                // Capture both sync and async disposal interfaces so DisposeAsync can await async owners without blocking.
                this._upstreamOwner = upstreamOwner as IDisposable;
                this._asyncUpstreamOwner = upstreamOwner as IAsyncDisposable;
        }

        /// <summary>Gets the readable upstream image stream.</summary>
        public Stream Content { get; }

        /// <summary>Gets the image MIME media type.</summary>
        public string ContentType { get; }

        /// <summary>Gets the optional upstream file name.</summary>
        public string? FileName { get; }

        /// <summary>Gets the optional upstream byte length.</summary>
        public long? ContentLength { get; }

        /// <summary>
        /// Synchronously disposes <see cref="Content"/> and any synchronous upstream response owner.
        /// </summary>
        public void Dispose()
        {
                // Dispose the stream first before releasing the owning HTTP response container.
                this.Content.Dispose();
                this._upstreamOwner?.Dispose();
        }

        /// <summary>
        /// Asynchronously disposes <see cref="Content"/> and releases the upstream response owner.
        /// </summary>
        /// <returns>A <see cref="ValueTask"/> representing the asynchronous disposal operation.</returns>
        public async ValueTask DisposeAsync()
        {
                await this.Content.DisposeAsync().ConfigureAwait(continueOnCapturedContext: false);

                // Prefer IAsyncDisposable on the upstream owner when available; fall back to synchronous IDisposable otherwise.
                if (this._asyncUpstreamOwner is not null)
                {
                        await this._asyncUpstreamOwner.DisposeAsync().ConfigureAwait(continueOnCapturedContext: false);
                }
                else
                {
                        this._upstreamOwner?.Dispose();
                }
        }
}


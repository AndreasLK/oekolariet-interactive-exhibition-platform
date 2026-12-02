using ScreenManagerService.Application.Models;

namespace ScreenManagerService.Application.Interfaces;

/// <summary>
/// Streams image binaries from ContentService on behalf of authorized screens without local storage.
/// </summary>
/// <remarks>
/// Non-standard live asset proxying: Opens a streaming connection to ContentService rather than buffering
/// image payloads in memory or caching files on ScreenManagerService's local disk.
/// <para>
/// What we gain (Pros): Minimal memory overhead on large media assets and zero stale cache invalidation across ContentService updates.
/// What we lose (Cons): Couples asset downloads to ContentService availability and requires callers to dispose the returned <see cref="ProxiedImageStream"/> deterministically.
/// </para>
/// </remarks>
public interface IContentImageProxy
{
        /// <summary>
        /// Opens a live streaming download for <paramref name="imageId"/> from ContentService.
        /// </summary>
        /// <param name="imageId">The ContentService image identifier.</param>
        /// <param name="cancellationToken">A token to cancel the operation.</param>
        /// <returns>A disposable <see cref="ProxiedImageStream"/> owning the upstream stream and HTTP response.</returns>
        public Task<ProxiedImageStream> OpenImageStreamAsync(
                Guid imageId,
                CancellationToken cancellationToken = default);
}


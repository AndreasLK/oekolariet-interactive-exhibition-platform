namespace ScreenManagerService.Application.Interfaces.Repositories;

/// <summary>
/// Persists and queries per-screen image asset allowlists.
/// </summary>
/// <remarks>
/// Non-standard snapshot allowlist replacement: <see cref="ReplaceForScreenAsync"/> overwrites the full set of permitted
/// ContentService image IDs for a screen whenever a dispatch includes <c>AllowedImageIds</c>, rather than managing incremental add/remove diffs.
/// <para>
/// What we gain (Pros): Simple idempotent state synchronization where a screen's allowlist always matches its currently assigned exhibition content.
/// What we lose (Cons): Partial/delta updates are not supported; callers sending <c>AllowedImageIds</c> must pass the complete set of images the screen needs.
/// </para>
/// </remarks>
public interface IScreenAllowedAssetRepository
{
        /// <summary>
        /// Atomically replaces the active image allowlist for <paramref name="screenId"/>.
        /// </summary>
        /// <param name="screenId">The target screen identifier.</param>
        /// <param name="imageIds">The complete set of ContentService image identifiers permitted for this screen (empty GUIDs and duplicates are ignored by the repository).</param>
        /// <param name="grantedAtUtc">The UTC timestamp when the permissions are granted.</param>
        /// <param name="cancellationToken">A token to cancel the operation.</param>
        /// <returns>A task representing the asynchronous replacement operation.</returns>
        public Task ReplaceForScreenAsync(
                Guid screenId,
                IReadOnlyCollection<Guid> imageIds,
                DateTimeOffset grantedAtUtc,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Checks whether <paramref name="screenId"/> is permitted to access <paramref name="imageId"/>.
        /// </summary>
        /// <param name="screenId">The requesting screen identifier.</param>
        /// <param name="imageId">The requested ContentService image identifier.</param>
        /// <param name="cancellationToken">A token to cancel the operation.</param>
        /// <returns><see langword="true"/> if the image is in the screen's allowlist; otherwise <see langword="false"/>.</returns>
        public Task<bool> IsAllowedAsync(
                Guid screenId,
                Guid imageId,
                CancellationToken cancellationToken = default);
}


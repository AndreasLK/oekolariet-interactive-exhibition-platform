using Microsoft.EntityFrameworkCore;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Infrastructure.Persistence;

namespace ScreenManagerService.Infrastructure.Repositories;

/// <summary>
/// SQL Server EF Core implementation of <see cref="IScreenAllowedAssetRepository"/> managing per-screen
/// ContentService image allowlists.
/// </summary>
/// <remarks>
/// Non-standard allowlist replacement: Replaces a screen's entire <c>ScreenAllowedAssets</c> set using
/// remove-and-reinsert within a single <c>SaveChangesAsync</c> batch instead of computing row-by-row set diffs.
/// <para>
/// What we gain (Pros): Simple, bug-free replacement semantics inside EF Core's implicit unit-of-work transaction
/// whenever a screen's active bundle changes.
/// What we lose (Cons): Rewrites unchanged allowlist rows on replacement and relies on per-screen allowlists staying
/// small (typical exhibition layout asset counts).
/// </para>
/// </remarks>
public sealed class SqlServerScreenAllowedAssetRepository : IScreenAllowedAssetRepository
{
        /// <summary>
        /// Grace period for retaining previous allowlist grants so screens downloading active or rollback bundles do not hit 403 mid-update.
        /// </summary>
        private static readonly TimeSpan ALLOWLIST_GRACE_WINDOW = TimeSpan.FromMinutes(15);

        /// <summary>EF Core context providing tracked access to <c>ScreenAllowedAssets</c>.</summary>
        private readonly ScreenManagerDbContext _dbContext;

        /// <summary>
        /// Initializes a new instance of <see cref="SqlServerScreenAllowedAssetRepository"/>.
        /// </summary>
        /// <param name="dbContext">The scoped EF Core database context.</param>
        public SqlServerScreenAllowedAssetRepository(ScreenManagerDbContext dbContext)
        {
                this._dbContext = dbContext;
        }

        /// <summary>
        /// Atomically replaces the active image allowlist for <paramref name="screenId"/> with the distinct, non-empty
        /// identifiers in <paramref name="imageIds"/>.
        /// </summary>
        /// <remarks>
        /// Deletes existing grants and inserts new grants in a single <c>SaveChangesAsync</c> transaction so concurrent
        /// asset proxy requests never observe a partially replaced allowlist.
        /// </remarks>
        /// <param name="screenId">The target screen identifier.</param>
        /// <param name="imageIds">The ContentService image identifiers permitted for this screen.</param>
        /// <param name="grantedAtUtc">The UTC timestamp stamped on every inserted grant.</param>
        /// <param name="cancellationToken">Token used to cancel the read and save operations.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous replacement.</returns>
        public async Task ReplaceForScreenAsync(
                Guid screenId,
                IReadOnlyCollection<Guid> imageIds,
                DateTimeOffset grantedAtUtc,
                CancellationToken cancellationToken = default)
        {
                // Load existing grants for this screen so we can refresh overlapping images, retain recent previous-generation grants
                // within the grace window, and prune only stale grants inside one SaveChangesAsync transaction.
                List<ScreenAllowedAsset> existing = await this._dbContext.ScreenAllowedAssets
                        .Where(predicate: x => x.ScreenId == screenId)
                        .ToListAsync(cancellationToken: cancellationToken);

                // Filter out Guid.Empty and deduplicate before reconciling with existing rows so (ScreenId, ImageId) never collides.
                HashSet<Guid> targetImageIds = imageIds
                        .Where(predicate: id => id != Guid.Empty)
                        .ToHashSet();

                DateTimeOffset staleCutoffUtc = grantedAtUtc - ALLOWLIST_GRACE_WINDOW;
                Dictionary<Guid, ScreenAllowedAsset> existingByImageId = existing.ToDictionary(keySelector: x => x.ImageId);

                // Prune only grants that are neither in the new target set nor within the active/rollback grace window.
                List<ScreenAllowedAsset> expiredGrants = existing
                        .Where(predicate: x => !targetImageIds.Contains(item: x.ImageId) && x.GrantedAtUtc < staleCutoffUtc)
                        .ToList();

                if (expiredGrants.Count > 0)
                {
                        this._dbContext.ScreenAllowedAssets.RemoveRange(entities: expiredGrants);
                }

                // Refresh timestamps on overlapping images in place, and insert only newly added image IDs.
                List<ScreenAllowedAsset> newGrants = [];
                foreach (Guid targetImageId in targetImageIds)
                {
                        if (existingByImageId.TryGetValue(key: targetImageId, value: out ScreenAllowedAsset? currentGrant))
                        {
                                currentGrant.RefreshGrant(utcNow: grantedAtUtc);
                        }
                        else
                        {
                                newGrants.Add(item: ScreenAllowedAsset.Create(screenId: screenId, imageId: targetImageId, utcNow: grantedAtUtc));
                        }
                }

                if (newGrants.Count > 0)
                {
                        await this._dbContext.ScreenAllowedAssets.AddRangeAsync(entities: newGrants, cancellationToken: cancellationToken);
                }

                // SaveChangesAsync commits updates, removals, and insertions atomically in SQL Server.
                await this._dbContext.SaveChangesAsync(cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Checks whether <paramref name="screenId"/> is currently authorized to proxy <paramref name="imageId"/>.
        /// </summary>
        /// <param name="screenId">The requesting screen identifier.</param>
        /// <param name="imageId">The requested ContentService image identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the existence query.</param>
        /// <returns><see langword="true"/> if a matching composite key exists; otherwise <see langword="false"/>.</returns>
        public Task<bool> IsAllowedAsync(
                Guid screenId,
                Guid imageId,
                CancellationToken cancellationToken = default)
        {
                // AsNoTracking + AnyAsync executes a lightweight SQL EXISTS query against the clustered PK (ScreenId, ImageId).
                return this._dbContext.ScreenAllowedAssets
                        .AsNoTracking()
                        .AnyAsync(
                                predicate: x => x.ScreenId == screenId && x.ImageId == imageId,
                                cancellationToken: cancellationToken);
        }
}


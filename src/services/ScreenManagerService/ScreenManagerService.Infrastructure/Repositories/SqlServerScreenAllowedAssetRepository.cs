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
                // Load existing grants for this screen so EF Core batches DELETE + INSERT inside one SaveChangesAsync transaction.
                // Gain: Shares SaveChangesAsync's implicit single transaction without manual BeginTransactionAsync/CreateExecutionStrategy boilerplate
                // (unlike ExecuteDeleteAsync, which would commit immediately outside SaveChangesAsync).
                // Loss: Fetches existing ScreenAllowedAsset keys first instead of issuing an unconditional DELETE.
                List<ScreenAllowedAsset> existing = await this._dbContext.ScreenAllowedAssets
                        .Where(predicate: x => x.ScreenId == screenId)
                        .ToListAsync(cancellationToken: cancellationToken);

                if (existing.Count > 0)
                {
                        this._dbContext.ScreenAllowedAssets.RemoveRange(entities: existing);
                }

                // Filter out Guid.Empty and deduplicate before creating entities so the composite primary key
                // (ScreenId, ImageId) never collides inside the change tracker or SQL Server.
                List<ScreenAllowedAsset> replacements = imageIds
                        .Where(predicate: id => id != Guid.Empty)
                        .Distinct()
                        .Select(selector: id => ScreenAllowedAsset.Create(screenId: screenId, imageId: id, utcNow: grantedAtUtc))
                        .ToList();

                if (replacements.Count > 0)
                {
                        await this._dbContext.ScreenAllowedAssets.AddRangeAsync(entities: replacements, cancellationToken: cancellationToken);
                }

                // SaveChangesAsync commits both removals and insertions atomically in SQL Server.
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


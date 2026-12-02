using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Infrastructure.Persistence;

namespace ScreenManagerService.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of <see cref="IScreenCommandRepository"/> for queued off-LAN screen commands.
/// </summary>
/// <remarks>
/// Non-standard queuing pattern: Uses SQL Server transactions wrapped in EF Core's <c>IExecutionStrategy</c>
/// to lease and dispatch <see cref="ScreenCommand"/> rows during screen heartbeats instead of introducing an external
/// message broker (e.g., RabbitMQ or Azure Service Bus).
/// <para>
/// What we gain (Pros): Zero extra broker infrastructure to deploy or monitor, transactional consistency with
/// <c>Screens</c> state, lease-based redelivery for unacknowledged commands, and built-in <c>IsForced</c> priority
/// ordering ahead of normal commands.
/// What we lose (Cons): Delivery latency for off-LAN screens is bounded by the screen's heartbeat polling interval,
/// and concurrent heartbeat pulses rely on SQL Server transaction isolation rather than push consumer offsets.
/// </para>
/// </remarks>
public sealed class ScreenCommandRepository : IScreenCommandRepository
{
        /// <summary>EF Core context providing transactional access to <c>ScreenCommands</c>.</summary>
        private readonly ScreenManagerDbContext _dbContext;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenCommandRepository"/>.
        /// </summary>
        /// <param name="dbContext">The scoped EF Core database context.</param>
        public ScreenCommandRepository(ScreenManagerDbContext dbContext)
        {
                this._dbContext = dbContext;
        }

        /// <summary>
        /// Persists a newly created <see cref="ScreenCommand"/> immediately to SQL Server.
        /// </summary>
        /// <param name="command">The command entity to enqueue.</param>
        /// <param name="cancellationToken">Token used to cancel the insert and save operation.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous save.</returns>
        public async Task AddAsync(ScreenCommand command, CancellationToken cancellationToken = default)
        {
                await this._dbContext.ScreenCommands.AddAsync(entity: command, cancellationToken: cancellationToken);
                await this._dbContext.SaveChangesAsync(cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Loads a change-tracked <see cref="ScreenCommand"/> belonging to <paramref name="screenId"/>.
        /// </summary>
        /// <param name="screenId">The owning screen identifier (prevents cross-screen command access).</param>
        /// <param name="commandId">The command primary key.</param>
        /// <param name="cancellationToken">Token used to cancel the database lookup.</param>
        /// <returns>The tracked <see cref="ScreenCommand"/>, or <see langword="null"/> if no matching row exists.</returns>
        public Task<ScreenCommand?> FindByIdAsync(
                Guid screenId,
                Guid commandId,
                CancellationToken cancellationToken = default)
        {
                return this._dbContext.ScreenCommands
                        .FirstOrDefaultAsync(
                                predicate: c => c.ScreenId == screenId && c.CommandId == commandId,
                                cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Marks a batch of previously dispatched commands as acknowledged using a set-based SQL <c>UPDATE</c>.
        /// </summary>
        /// <remarks>
        /// Filters on <see cref="ScreenCommandStatus.Dispatched"/> so duplicate acknowledgments or commands that have not
        /// yet been dispatched are ignored idempotently without loading entities into the EF change tracker.
        /// </remarks>
        /// <param name="screenId">The owning screen identifier.</param>
        /// <param name="commandIds">The command identifiers reported as handled by the screen.</param>
        /// <param name="utcNow">The UTC acknowledgment timestamp recorded on updated rows.</param>
        /// <param name="cancellationToken">Token used to cancel the set-based update.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous update.</returns>
        public Task AcknowledgeBatchAsync(
                Guid screenId,
                IReadOnlyList<Guid> commandIds,
                DateTimeOffset utcNow,
                CancellationToken cancellationToken = default)
        {
                // Short-circuit empty batches to avoid an unnecessary database round-trip or empty IN() clause.
                if (commandIds.Count == 0)
                {
                        return Task.CompletedTask;
                }

                // Only transition Dispatched rows owned by screenId so stale/duplicate acks remain harmless.
                // Gain: Single set-based SQL UPDATE without loading entities or triggering change-tracker allocations.
                // Loss: Bypasses ScreenCommand.Acknowledge() domain hooks and does not report unmatched or already-acknowledged IDs.
                return this._dbContext.ScreenCommands
                        .Where(predicate: c => c.ScreenId == screenId
                                && commandIds.Contains(c.CommandId)
                                && c.Status == ScreenCommandStatus.Dispatched)
                        .ExecuteUpdateAsync(
                                setPropertyCalls: setters => setters
                                        .SetProperty(propertyExpression: c => c.Status, valueExpression: ScreenCommandStatus.Acknowledged)
                                        .SetProperty(propertyExpression: c => c.AcknowledgedAtUtc, valueExpression: utcNow),
                                cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Atomically claims non-expired pending (or lease-expired dispatched) commands for <paramref name="screenId"/>
        /// inside EF Core's transient-fault execution strategy.
        /// </summary>
        /// <remarks>
        /// Wraps <see cref="DispatchPendingCoreAsync"/> in <c>Database.CreateExecutionStrategy().ExecuteAsync(...)</c>
        /// because SQL Server's <c>EnableRetryOnFailure</c> rejects user-initiated transactions unless the entire
        /// transaction block is retried as a unit.
        /// </remarks>
        /// <param name="screenId">The target screen identifier.</param>
        /// <param name="utcNow">The current UTC timestamp used for expiration and lease stamping.</param>
        /// <param name="dispatchLease">Lease duration before an unacknowledged dispatched command becomes eligible for redelivery.</param>
        /// <param name="maxCount">Maximum number of commands to claim in this heartbeat batch.</param>
        /// <param name="onlyForcedCommands">
        /// When <see langword="true"/> (screen is mid-session with <c>CanAcceptChanges == false</c>), only commands with
        /// <see cref="ScreenCommand.IsForced"/> set to <see langword="true"/> are leased.
        /// </param>
        /// <param name="cancellationToken">Token used to cancel the transaction and SQL commands.</param>
        /// <returns>The list of claimed <see cref="ScreenCommand"/> instances updated to <see cref="ScreenCommandStatus.Dispatched"/>.</returns>
        public Task<IReadOnlyList<ScreenCommand>> DispatchPendingAsync(
                Guid screenId,
                DateTimeOffset utcNow,
                TimeSpan dispatchLease,
                int maxCount,
                bool onlyForcedCommands = false,
                CancellationToken cancellationToken = default)
        {
                // SqlServerRetryingExecutionStrategy requires manual transactions to execute inside CreateExecutionStrategy().
                IExecutionStrategy strategy = this._dbContext.Database.CreateExecutionStrategy();
                return strategy.ExecuteAsync(operation: () => this.DispatchPendingCoreAsync(
                        screenId: screenId,
                        utcNow: utcNow,
                        dispatchLease: dispatchLease,
                        maxCount: maxCount,
                        onlyForcedCommands: onlyForcedCommands,
                        cancellationToken: cancellationToken));
        }

        /// <summary>
        /// Flushes any tracked <see cref="ScreenCommand"/> mutations to SQL Server.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel the database save.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous save operation.</returns>
        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
                return this._dbContext.SaveChangesAsync(cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Selects eligible queued commands inside a database transaction, marks them <see cref="ScreenCommandStatus.Dispatched"/>
        /// via set-based <c>ExecuteUpdateAsync</c>, and synchronizes the returned in-memory instances.
        /// </summary>
        /// <param name="screenId">The target screen identifier.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <param name="dispatchLease">Lease window after which unacknowledged dispatched commands are re-leased.</param>
        /// <param name="maxCount">Maximum batch size to claim.</param>
        /// <param name="onlyForcedCommands">When <see langword="true"/>, suppresses non-forced commands while the screen is busy.</param>
        /// <param name="cancellationToken">Token used to cancel the transaction.</param>
        /// <returns>The claimed <see cref="ScreenCommand"/> list with updated dispatch metadata.</returns>
        private async Task<IReadOnlyList<ScreenCommand>> DispatchPendingCoreAsync(
                Guid screenId,
                DateTimeOffset utcNow,
                TimeSpan dispatchLease,
                int maxCount,
                bool onlyForcedCommands,
                CancellationToken cancellationToken)
        {
                // Any Dispatched row whose DispatchedAtUtc <= leaseCutoff has exceeded its ack lease and can be retried.
                DateTimeOffset leaseCutoff = utcNow.Subtract(value: dispatchLease);

                // Uses default READ COMMITTED isolation rather than raw SQL UPDLOCK/READPAST table hints.
                // Gain: Pure LINQ/EF Core queryability without provider-specific lock hints or lock contention.
                // Loss: If two heartbeats for the exact same ScreenId race concurrently, both could claim the same batch;
                // screens mitigate duplicate execution via X-Command-Id idempotency.
                await using IDbContextTransaction transaction = await this._dbContext.Database.BeginTransactionAsync(cancellationToken: cancellationToken);

                // Query with AsNoTracking because the state transition below uses set-based ExecuteUpdateAsync.
                // When onlyForcedCommands is true (screen is busy mid-session), non-forced commands remain Pending
                // until the screen sends a ready pulse. Forced commands are also prioritized ahead of normal ones.
                List<ScreenCommand> candidates = await this._dbContext.ScreenCommands
                        .AsNoTracking()
                        .Where(predicate: c => c.ScreenId == screenId
                                && c.ExpiresAtUtc > utcNow
                                && (!onlyForcedCommands || c.IsForced)
                                && (c.Status == ScreenCommandStatus.Pending
                                        || (c.Status == ScreenCommandStatus.Dispatched && c.DispatchedAtUtc <= leaseCutoff)))
                        .OrderByDescending(keySelector: c => c.IsForced)
                        .ThenBy(keySelector: c => c.CreatedAtUtc)
                        .Take(count: maxCount)
                        .ToListAsync(cancellationToken: cancellationToken);

                if (candidates.Count == 0)
                {
                        await transaction.CommitAsync(cancellationToken: cancellationToken);
                        return candidates;
                }

                // Stamp Status = Dispatched and DispatchedAtUtc = utcNow in one set-based UPDATE before committing
                // so the lease timer starts immediately and subsequent heartbeats will not re-claim the same batch.
                List<Guid> claimedIds = candidates.Select(selector: c => c.CommandId).ToList();
                await this._dbContext.ScreenCommands
                        .Where(predicate: c => claimedIds.Contains(c.CommandId))
                        .ExecuteUpdateAsync(
                                setPropertyCalls: setters => setters
                                        .SetProperty(propertyExpression: c => c.Status, valueExpression: ScreenCommandStatus.Dispatched)
                                        .SetProperty(propertyExpression: c => c.DispatchedAtUtc, valueExpression: utcNow),
                                cancellationToken: cancellationToken);

                await transaction.CommitAsync(cancellationToken: cancellationToken);

                // Because ExecuteUpdateAsync bypasses materialized AsNoTracking objects, mirror the state transition
                // in memory so callers receive accurate Status and DispatchedAtUtc values.
                foreach (ScreenCommand item in candidates)
                {
                        item.MarkDispatched(utcNow: utcNow);
                }

                return candidates;
        }
}


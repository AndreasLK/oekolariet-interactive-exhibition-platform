using System.Data.Common;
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
        /// <summary>
        /// Atomic SQL Server CTE claim statement using <c>UPDLOCK, READPAST, ROWLOCK</c> so concurrent heartbeat
        /// requests for the same screen never lease the same command twice.
        /// </summary>
        private const string CLAIM_PENDING_COMMANDS_SQL = $"""
                WITH NextCommands AS (
                        SELECT TOP (@maxCount) CommandId
                        FROM [{PersistenceConstants.SCREEN_COMMANDS_TABLE_NAME}] WITH (UPDLOCK, READPAST, ROWLOCK)
                        WHERE ScreenId = @screenId
                                AND ExpiresAtUtc > @utcNow
                                AND (@onlyForced = 0 OR IsForced = 1)
                                AND (
                                        Status = @pendingStatus
                                        OR (Status = @dispatchedStatus AND DispatchedAtUtc <= @leaseCutoff)
                                )
                        ORDER BY IsForced DESC, CreatedAtUtc ASC
                )
                UPDATE target
                SET Status = @dispatchedStatus,
                        DispatchedAtUtc = @utcNow
                OUTPUT INSERTED.CommandId
                FROM [{PersistenceConstants.SCREEN_COMMANDS_TABLE_NAME}] AS target
                INNER JOIN NextCommands AS nextRow ON target.CommandId = nextRow.CommandId;
                """;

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
        /// Atomically claims eligible queued commands in SQL Server using <c>UPDLOCK, READPAST, ROWLOCK</c>,
        /// then loads the claimed rows in priority order via EF Core.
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
                if (maxCount <= 0)
                {
                        return [];
                }

                // Any Dispatched row whose DispatchedAtUtc <= leaseCutoff has exceeded its ack lease and can be retried.
                DateTimeOffset leaseCutoff = utcNow.Subtract(value: dispatchLease);

                await using IDbContextTransaction transaction = await this._dbContext.Database.BeginTransactionAsync(cancellationToken: cancellationToken);

                // Claim CommandIds in a single atomic UPDATE statement with UPDLOCK, READPAST, ROWLOCK.
                // Gain: Eliminates the READ COMMITTED double-lease race between concurrent heartbeats without S-to-X deadlocks.
                // Loss: Uses SQL Server-specific table hints rather than provider-agnostic LINQ.
                List<Guid> claimedIds = await this.ClaimCommandIdsAsync(
                        transaction: transaction,
                        screenId: screenId,
                        utcNow: utcNow,
                        leaseCutoff: leaseCutoff,
                        maxCount: maxCount,
                        onlyForcedCommands: onlyForcedCommands,
                        cancellationToken: cancellationToken);

                if (claimedIds.Count == 0)
                {
                        await transaction.CommitAsync(cancellationToken: cancellationToken);
                        return [];
                }

                // Re-query claimed rows via AsNoTracking so EF Core materializes every column and preserves IsForced/CreatedAtUtc ordering
                // (UPDATE ... OUTPUT does not guarantee CTE ORDER BY order).
                List<ScreenCommand> claimed = await this._dbContext.ScreenCommands
                        .AsNoTracking()
                        .Where(predicate: c => claimedIds.Contains(c.CommandId))
                        .OrderByDescending(keySelector: c => c.IsForced)
                        .ThenBy(keySelector: c => c.CreatedAtUtc)
                        .ToListAsync(cancellationToken: cancellationToken);

                await transaction.CommitAsync(cancellationToken: cancellationToken);
                return claimed;
        }

        /// <summary>
        /// Executes the atomic SQL Server CTE claim command and returns the leased <see cref="ScreenCommand.CommandId"/> values.
        /// </summary>
        private async Task<List<Guid>> ClaimCommandIdsAsync(
                IDbContextTransaction transaction,
                Guid screenId,
                DateTimeOffset utcNow,
                DateTimeOffset leaseCutoff,
                int maxCount,
                bool onlyForcedCommands,
                CancellationToken cancellationToken)
        {
                await using DbCommand command = this._dbContext.Database.GetDbConnection().CreateCommand();
                command.Transaction = transaction.GetDbTransaction();
                command.CommandText = CLAIM_PENDING_COMMANDS_SQL;

                AddParameter(command: command, name: "@maxCount", value: maxCount);
                AddParameter(command: command, name: "@screenId", value: screenId);
                AddParameter(command: command, name: "@utcNow", value: utcNow);
                AddParameter(command: command, name: "@onlyForced", value: onlyForcedCommands ? 1 : 0);
                AddParameter(command: command, name: "@pendingStatus", value: (int)ScreenCommandStatus.Pending);
                AddParameter(command: command, name: "@dispatchedStatus", value: (int)ScreenCommandStatus.Dispatched);
                AddParameter(command: command, name: "@leaseCutoff", value: leaseCutoff);

                List<Guid> claimedIds = [];
                await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken: cancellationToken);
                while (await reader.ReadAsync(cancellationToken: cancellationToken))
                {
                        claimedIds.Add(item: reader.GetGuid(ordinal: 0));
                }

                return claimedIds;
        }

        /// <summary>
        /// Creates and attaches a named <see cref="DbParameter"/> to <paramref name="command"/>.
        /// </summary>
        private static void AddParameter(DbCommand command, string name, object value)
        {
                DbParameter parameter = command.CreateParameter();
                parameter.ParameterName = name;
                parameter.Value = value;
                command.Parameters.Add(value: parameter);
        }
}


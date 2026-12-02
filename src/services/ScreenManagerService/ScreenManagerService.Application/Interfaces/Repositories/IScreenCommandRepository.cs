using ScreenManagerService.Domain.Entities;

namespace ScreenManagerService.Application.Interfaces.Repositories;

/// <summary>
/// Persistence repository for <see cref="ScreenCommand"/> queueing, dispatch, and acknowledgment.
/// </summary>
/// <remarks>
/// Non-standard SQL-backed command queue: Implements off-LAN command queueing, priority ordering (<c>IsForced</c> first),
/// lease-based redelivery, and batch acknowledgments directly in SQL Server using EF Core transactions and set-based updates
/// instead of deploying an external message broker (such as RabbitMQ or Azure Service Bus).
/// <para>
/// What we gain (Pros): Zero extra broker infrastructure to host on exhibition servers, transactional consistency with screen readiness state, and built-in TTL expiration.
/// What we lose (Cons): Pull-based delivery latency tied to heartbeat intervals for off-LAN kiosks and SQL row contention if command throughput grows very large.
/// </para>
/// </remarks>
public interface IScreenCommandRepository
{
        /// <summary>
        /// Adds a new queued <see cref="ScreenCommand"/> and saves it to persistence immediately.
        /// </summary>
        /// <param name="command">The command entity to enqueue.</param>
        /// <param name="cancellationToken">A token to cancel the database operation.</param>
        /// <returns>A task representing the asynchronous insert operation.</returns>
        public Task AddAsync(ScreenCommand command, CancellationToken cancellationToken = default);

        /// <summary>
        /// Loads a tracked <see cref="ScreenCommand"/> scoped to both <paramref name="screenId"/> and <paramref name="commandId"/>.
        /// </summary>
        /// <param name="screenId">The owning screen identifier.</param>
        /// <param name="commandId">The command identifier.</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>The tracked <see cref="ScreenCommand"/> if found; otherwise <see langword="null"/>.</returns>
        public Task<ScreenCommand?> FindByIdAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Acknowledges a batch of dispatched commands for a screen using a set-based update without loading entities.
        /// </summary>
        /// <param name="screenId">The owning screen identifier.</param>
        /// <param name="commandIds">The dispatched command identifiers confirmed by the screen.</param>
        /// <param name="utcNow">The UTC acknowledgment timestamp applied to matched commands.</param>
        /// <param name="cancellationToken">A token to cancel the database operation.</param>
        /// <returns>A task representing the asynchronous batch update.</returns>
        public Task AcknowledgeBatchAsync(
                Guid screenId,
                IReadOnlyList<Guid> commandIds,
                DateTimeOffset utcNow,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Atomically claims non-expired pending (or lease-expired dispatched) commands for a screen within a transaction and marks them dispatched.
        /// </summary>
        /// <param name="screenId">The target screen identifier.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <param name="dispatchLease">Lease duration before an unacknowledged dispatched command becomes eligible for redelivery.</param>
        /// <param name="maxCount">Maximum number of commands to claim in this heartbeat batch.</param>
        /// <param name="onlyForcedCommands">
        /// When <see langword="true"/> (the screen is currently busy mid-session), only commands with
        /// <see cref="ScreenCommand.IsForced"/> set to <see langword="true"/> are claimed; normal commands
        /// remain queued until the screen pulses <c>CanAcceptChanges = true</c>.
        /// </param>
        /// <param name="cancellationToken">Token to cancel the asynchronous operation.</param>
        /// <returns>The list of claimed <see cref="ScreenCommand"/> instances ordered by <c>IsForced</c> descending then <c>CreatedAtUtc</c>.</returns>
        public Task<IReadOnlyList<ScreenCommand>> DispatchPendingAsync(
                Guid screenId,
                DateTimeOffset utcNow,
                TimeSpan dispatchLease,
                int maxCount,
                bool onlyForcedCommands = false,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Persists pending changes on tracked <see cref="ScreenCommand"/> entities.
        /// </summary>
        /// <param name="cancellationToken">A token to cancel the database save operation.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}


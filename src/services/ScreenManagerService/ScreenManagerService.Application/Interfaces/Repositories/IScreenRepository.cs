using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.ValueObjects;

namespace ScreenManagerService.Application.Interfaces.Repositories;

/// <summary>
/// Persistence repository for <see cref="Screen"/> lifecycle, optimistic enrollment inserts, and high-write heartbeat updates.
/// </summary>
/// <remarks>
/// Non-standard hybrid aggregate &amp; set-based persistence: Lifecycle mutations (<c>Approve</c>, <c>Revoke</c>, <c>RotateSecret</c>,
/// <c>UpdateMetadata</c>) load tracked aggregates, whereas high-frequency heartbeats and offline sweeps bypass EF Core change tracking
/// via set-based SQL updates (<see cref="RecordHeartbeatAsync"/> and <see cref="MarkExpiredScreensOfflineAsync"/>).
/// <para>
/// What we gain (Pros): Eliminates read-before-write round-trips on high-frequency kiosk heartbeats and avoids optimistic concurrency races during background offline sweeps.
/// What we lose (Cons): Set-based SQL paths bypass <see cref="Screen"/> instance methods, so column invariants must remain aligned in Infrastructure.
/// </para>
/// </remarks>
public interface IScreenRepository
{
        /// <summary>
        /// Loads a tracked <see cref="Screen"/> aggregate by its primary key.
        /// </summary>
        /// <param name="screenId">The unique screen identifier.</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>The tracked <see cref="Screen"/> if found; otherwise <see langword="null"/>.</returns>
        public Task<Screen?> FindByIdAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Loads a tracked <see cref="Screen"/> matching either <paramref name="nodeId"/> or <paramref name="normalizedMac"/>.
        /// </summary>
        /// <param name="nodeId">The trimmed screen node identifier.</param>
        /// <param name="normalizedMac">Optional canonical uppercase colon-delimited MAC address.</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>The matching tracked <see cref="Screen"/> if found; otherwise <see langword="null"/>.</returns>
        public Task<Screen?> FindByNodeOrMacAsync(string nodeId, string? normalizedMac, CancellationToken cancellationToken = default);

        /// <summary>
        /// Attempts to persist a new screen enrollment, returning <see langword="false"/> if a concurrent insert violated a unique index on node ID or MAC address.
        /// </summary>
        /// <param name="screen">The new pending <see cref="Screen"/> aggregate to insert.</param>
        /// <param name="cancellationToken">A token to cancel the database insert.</param>
        /// <returns><see langword="true"/> if the insert succeeded; <see langword="false"/> if a concurrent registration won the unique constraint race.</returns>
        public Task<bool> TryAddAsync(Screen screen, CancellationToken cancellationToken = default);

        /// <summary>
        /// Performs a set-based high-write heartbeat update for an approved screen without change tracking,
        /// recording network endpoints, specs, presence, and whether the screen can currently accept changes.
        /// </summary>
        /// <remarks>
        /// Non-standard set-based heartbeat persistence: Uses a set-based SQL <c>UPDATE</c> rather than loading and tracking the <see cref="Screen"/> aggregate.
        /// <para>
        /// What we gain (Pros): Eliminates a read round-trip and EF change-tracking overhead on high-frequency pulses.
        /// What we lose (Cons): Bypasses domain entity methods, so column invariants must be mirrored in the repository query.
        /// </para>
        /// </remarks>
        /// <param name="screenId">The unique identifier of the screen.</param>
        /// <param name="publicIpAddress">Observed public IP address.</param>
        /// <param name="localIpAddress">Reported LAN IP address.</param>
        /// <param name="reachableBaseUrl">Reported directly reachable HTTP(S) base URL.</param>
        /// <param name="appVersion">Reported running application version.</param>
        /// <param name="specs">Optional hardware/software specifications.</param>
        /// <param name="canAcceptChanges">
        /// <see langword="true"/> if the screen is idle and ready for disruptive updates;
        /// <see langword="false"/> if a visitor/child is mid-session.
        /// </param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <param name="cancellationToken">Token to cancel the asynchronous operation.</param>
        /// <returns><see langword="true"/> if an approved screen matched and was updated; otherwise <see langword="false"/>.</returns>
        public Task<bool> RecordHeartbeatAsync(
                Guid screenId,
                string? publicIpAddress,
                string? localIpAddress,
                string? reachableBaseUrl,
                string? appVersion,
                ScreenSpecs? specs,
                bool canAcceptChanges,
                DateTimeOffset utcNow,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Atomically transitions online approved screens whose last heartbeat precedes <paramref name="cutoffUtc"/> to offline and returns their IDs.
        /// </summary>
        /// <param name="cutoffUtc">The heartbeat expiration threshold (<c>utcNow - HeartbeatTimeoutSeconds</c>).</param>
        /// <param name="utcNow">The current UTC timestamp recorded on updated rows.</param>
        /// <param name="cancellationToken">A token to cancel the database update.</param>
        /// <returns>The list of screen IDs transitioned to <c>Offline</c> in this sweep.</returns>
        public Task<IReadOnlyList<Guid>> MarkExpiredScreensOfflineAsync(
                DateTimeOffset cutoffUtc,
                DateTimeOffset utcNow,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Persists pending changes on tracked <see cref="Screen"/> aggregates.
        /// </summary>
        /// <param name="cancellationToken">A token to cancel the database save operation.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}


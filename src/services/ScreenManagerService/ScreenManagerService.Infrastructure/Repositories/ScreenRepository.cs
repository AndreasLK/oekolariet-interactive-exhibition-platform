using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.ValueObjects;
using ScreenManagerService.Infrastructure.Persistence;

namespace ScreenManagerService.Infrastructure.Repositories;

/// <summary>
/// SQL Server implementation of <see cref="IScreenRepository"/> optimized for high-frequency heartbeats,
/// race-safe enrollment, and atomic presence sweeps.
/// </summary>
/// <remarks>
/// Non-standard high-write heartbeat persistence: Uses EF Core <c>ExecuteUpdateAsync</c> in
/// <see cref="RecordHeartbeatAsync"/> to update <see cref="Screen"/> rows in place without loading or tracking the aggregate.
/// <para>
/// What we gain (Pros): Eliminates a read round-trip and EF change-tracker allocations on frequent heartbeat pulses.
/// What we lose (Cons): Bypasses <see cref="Screen"/> domain methods and EF Core save interceptors, so readiness and
/// audit timestamp invariants must be mirrored explicitly in the update expression.
/// </para>
/// Non-standard atomic offline sweep: Executes raw T-SQL <c>UPDATE ... OUTPUT INSERTED.[ScreenId]</c> via
/// <c>SqlQueryRaw</c> in <see cref="MarkExpiredScreensOfflineAsync"/> instead of querying and updating entities in two steps.
/// <para>
/// What we gain (Pros): Atomically transitions expired rows and returns only the exact screen IDs flipped by this
/// sweep, preventing duplicate offline alerts across concurrent replicas.
/// What we lose (Cons): Relies on SQL Server-specific <c>OUTPUT INSERTED</c> syntax and literal table/column names.
/// </para>
/// Non-standard idempotent enrollment: Relies on <see cref="TryAddAsync"/> catching SQL Server unique-constraint
/// error numbers (<c>2601</c>/<c>2627</c>) rather than acquiring an explicit application lock before inserting.
/// <para>
/// What we gain (Pros): Handles concurrent enrollment races with zero extra locking round-trips on the happy path.
/// What we lose (Cons): Coupled to <see cref="SqlException.Number"/> SQL Server error codes.
/// </para>
/// </remarks>
public sealed class ScreenRepository : IScreenRepository
{
        /// <summary>EF Core context providing tracked entity access and set-based SQL operations on <c>Screens</c>.</summary>
        private readonly ScreenManagerDbContext _dbContext;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenRepository"/>.
        /// </summary>
        /// <param name="dbContext">The scoped EF Core database context.</param>
        public ScreenRepository(ScreenManagerDbContext dbContext)
        {
                this._dbContext = dbContext;
        }

        /// <summary>
        /// Loads a change-tracked <see cref="Screen"/> aggregate by its primary key.
        /// </summary>
        /// <param name="screenId">The unique screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>The tracked <see cref="Screen"/>, or <see langword="null"/> if not found.</returns>
        public Task<Screen?> FindByIdAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                return this._dbContext.Screens
                        .FirstOrDefaultAsync(predicate: x => x.ScreenId == screenId, cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Loads a change-tracked <see cref="Screen"/> matching either <paramref name="nodeId"/> or <paramref name="normalizedMac"/>.
        /// </summary>
        /// <remarks>
        /// Omits the MAC predicate when <paramref name="normalizedMac"/> is null or whitespace so screens without a
        /// MAC address are matched strictly by <paramref name="nodeId"/>.
        /// </remarks>
        /// <param name="nodeId">The logical screen node identifier.</param>
        /// <param name="normalizedMac">Optional canonical uppercase colon-delimited MAC address.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>The matching tracked <see cref="Screen"/>, or <see langword="null"/> if none exists.</returns>
        public Task<Screen?> FindByNodeOrMacAsync(
                string nodeId,
                string? normalizedMac,
                CancellationToken cancellationToken = default)
        {
                // Avoid comparing MacAddress when no MAC was supplied; filtered unique index permits multiple NULLs.
                if (string.IsNullOrWhiteSpace(value: normalizedMac))
                {
                        return this._dbContext.Screens
                                .FirstOrDefaultAsync(predicate: x => x.NodeId == nodeId, cancellationToken: cancellationToken);
                }

                return this._dbContext.Screens
                        .FirstOrDefaultAsync(
                                predicate: x => x.NodeId == nodeId || x.MacAddress == normalizedMac,
                                cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Attempts to insert a new <see cref="Screen"/>, returning <see langword="false"/> if a concurrent enrollment
        /// claimed the same primary key, <c>NodeId</c>, or <c>MacAddress</c>.
        /// </summary>
        /// <remarks>
        /// On unique-constraint collision, detaches <paramref name="screen"/> from the EF Core change tracker so
        /// subsequent <c>SaveChangesAsync</c> calls on the same scoped <see cref="ScreenManagerDbContext"/> do not retry
        /// the conflicting insert.
        /// </remarks>
        /// <param name="screen">The new <see cref="Screen"/> aggregate to persist.</param>
        /// <param name="cancellationToken">Token used to cancel the insert operation.</param>
        /// <returns><see langword="true"/> if inserted; <see langword="false"/> on SQL Server unique key/index conflict.</returns>
        /// <exception cref="DbUpdateException">Propagates if the database failure is not a SQL Server unique-constraint violation.</exception>
        public async Task<bool> TryAddAsync(Screen screen, CancellationToken cancellationToken = default)
        {
                await this._dbContext.Screens.AddAsync(entity: screen, cancellationToken: cancellationToken);

                try
                {
                        await this._dbContext.SaveChangesAsync(cancellationToken: cancellationToken);
                        return true;
                }
                catch (DbUpdateException ex) when (IsUniqueConstraintViolation(exception: ex))
                {
                        // Detach the colliding entity so this scoped DbContext remains usable for re-reading the winner row.
                        this._dbContext.Entry(entity: screen).State = EntityState.Detached;
                        return false;
                }
        }

        /// <summary>
        /// Performs a single set-based SQL <c>UPDATE</c> recording a heartbeat, endpoints, specs, and readiness state
        /// for an approved screen without loading the entity.
        /// </summary>
        /// <remarks>
        /// Null optional parameters preserve existing persisted column values via SQL <c>COALESCE</c> (<c>??</c>),
        /// while <see cref="ScreenRegistrationStatus.Approved"/> is enforced in the <c>WHERE</c> clause so pending or
        /// revoked screens cannot mark themselves online.
        /// </remarks>
        /// <param name="screenId">The unique screen identifier.</param>
        /// <param name="publicIpAddress">Observed external IP address, or <see langword="null"/> to preserve existing.</param>
        /// <param name="localIpAddress">Reported LAN IP address, or <see langword="null"/> to preserve existing.</param>
        /// <param name="reachableBaseUrl">Reported directly reachable HTTP(S) base URL, or <see langword="null"/> to preserve existing.</param>
        /// <param name="appVersion">Reported running app version (falls back to <c>specs?.AppVersion</c>).</param>
        /// <param name="specs">Optional hardware/software specs whose non-null fields overwrite stored columns.</param>
        /// <param name="canAcceptChanges"><see langword="true"/> if the screen is idle; <see langword="false"/> if mid-session.</param>
        /// <param name="utcNow">The current UTC timestamp applied to heartbeat, readiness, and update columns.</param>
        /// <param name="cancellationToken">Token used to cancel the set-based update.</param>
        /// <returns><see langword="true"/> if an approved screen matched and was updated; otherwise <see langword="false"/>.</returns>
        public async Task<bool> RecordHeartbeatAsync(
                Guid screenId,
                string? publicIpAddress,
                string? localIpAddress,
                string? reachableBaseUrl,
                string? appVersion,
                ScreenSpecs? specs,
                bool canAcceptChanges,
                DateTimeOffset utcNow,
                CancellationToken cancellationToken = default)
        {
                // Extract owned ScreenSpecs fields into local primitives so EF Core translates them into SQL parameters cleanly.
                string? effectiveAppVersion = appVersion ?? specs?.AppVersion;
                int? width = specs?.ResolutionWidth;
                int? height = specs?.ResolutionHeight;
                string? orientation = specs?.Orientation;
                string? osInfo = specs?.OsInfo;
                string? metadataJson = specs?.MetadataJson;

                // Single set-based round-trip avoids loading/change-tracking Screen on every heartbeat, and gates on
                // RegistrationStatus == Approved so unapproved/revoked screens cannot reactivate via heartbeats.
                // Nullable parameters coalesce with existing column values so partial heartbeats never erase prior specs.
                // ReadinessUpdatedAtUtc and UpdatedAtUtc are stamped explicitly to match Screen.UpdateReadiness().
                int affected = await this._dbContext.Screens
                        .Where(predicate: s => s.ScreenId == screenId && s.RegistrationStatus == ScreenRegistrationStatus.Approved)
                        .ExecuteUpdateAsync(
                                setPropertyCalls: setters => setters
                                        .SetProperty(propertyExpression: s => s.LastHeartbeatUtc, valueExpression: utcNow)
                                        .SetProperty(propertyExpression: s => s.UpdatedAtUtc, valueExpression: utcNow)
                                        .SetProperty(propertyExpression: s => s.PresenceStatus, valueExpression: ScreenPresenceStatus.Online)
                                        .SetProperty(propertyExpression: s => s.CanAcceptChanges, valueExpression: canAcceptChanges)
                                        .SetProperty(propertyExpression: s => s.ReadinessUpdatedAtUtc, valueExpression: utcNow)
                                        .SetProperty(propertyExpression: s => s.PublicIpAddress, valueExpression: s => publicIpAddress ?? s.PublicIpAddress)
                                        .SetProperty(propertyExpression: s => s.LocalIpAddress, valueExpression: s => localIpAddress ?? s.LocalIpAddress)
                                        .SetProperty(propertyExpression: s => s.ReachableBaseUrl, valueExpression: s => reachableBaseUrl ?? s.ReachableBaseUrl)
                                        .SetProperty(propertyExpression: s => s.Specs.AppVersion, valueExpression: s => effectiveAppVersion ?? s.Specs.AppVersion)
                                        .SetProperty(propertyExpression: s => s.Specs.ResolutionWidth, valueExpression: s => width ?? s.Specs.ResolutionWidth)
                                        .SetProperty(propertyExpression: s => s.Specs.ResolutionHeight, valueExpression: s => height ?? s.Specs.ResolutionHeight)
                                        .SetProperty(propertyExpression: s => s.Specs.Orientation, valueExpression: s => orientation ?? s.Specs.Orientation)
                                        .SetProperty(propertyExpression: s => s.Specs.OsInfo, valueExpression: s => osInfo ?? s.Specs.OsInfo)
                                        .SetProperty(propertyExpression: s => s.Specs.MetadataJson, valueExpression: s => metadataJson ?? s.Specs.MetadataJson),
                                cancellationToken: cancellationToken);

                return affected > 0;
        }

        /// <summary>
        /// Atomically transitions online screens whose <see cref="Screen.LastHeartbeatUtc"/> precedes
        /// <paramref name="cutoffUtc"/> to <see cref="ScreenPresenceStatus.Offline"/> and returns their IDs.
        /// </summary>
        /// <param name="cutoffUtc">Expiration threshold; screens with heartbeats strictly older than this are marked offline.</param>
        /// <param name="utcNow">The current UTC timestamp written to <c>UpdatedAtUtc</c>.</param>
        /// <param name="cancellationToken">Token used to cancel the raw SQL update.</param>
        /// <returns>Identifiers of the exact screens transitioned from <c>Online</c> to <c>Offline</c>.</returns>
        public async Task<IReadOnlyList<Guid>> MarkExpiredScreensOfflineAsync(
                DateTimeOffset cutoffUtc,
                DateTimeOffset utcNow,
                CancellationToken cancellationToken = default)
        {
                // Atomic UPDATE ... OUTPUT INSERTED guarantees transitioned IDs match the exact rows flipped offline
                // in SQL Server (utilizing IX_Screens_PresenceStatus_LastHeartbeatUtc) without concurrent double-firing.
                // EF Core parameterizes {0}..{3} safely; NULL LastHeartbeatUtc values evaluate to UNKNOWN for "< {3}" and stay untouched.
                List<Guid> transitionedIds = await this._dbContext.Database
                        .SqlQueryRaw<Guid>(
                                sql: "UPDATE [Screens] SET [PresenceStatus] = {0}, [UpdatedAtUtc] = {1} OUTPUT INSERTED.[ScreenId] WHERE [PresenceStatus] = {2} AND [LastHeartbeatUtc] < {3}",
                                (int)ScreenPresenceStatus.Offline,
                                utcNow,
                                (int)ScreenPresenceStatus.Online,
                                cutoffUtc)
                        .ToListAsync(cancellationToken: cancellationToken);

                return transitionedIds;
        }

        /// <summary>
        /// Flushes any tracked <see cref="Screen"/> aggregate changes to SQL Server.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel the save operation.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous save.</returns>
        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
                return this._dbContext.SaveChangesAsync(cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Checks whether a <see cref="DbUpdateException"/> wraps a SQL Server unique index (<c>2601</c>) or
        /// primary-key/unique-constraint (<c>2627</c>) violation.
        /// </summary>
        /// <param name="exception">The EF Core exception thrown during <c>SaveChangesAsync</c>.</param>
        /// <returns><see langword="true"/> if the inner exception is a SQL Server uniqueness error; otherwise <see langword="false"/>.</returns>
        private static bool IsUniqueConstraintViolation(DbUpdateException exception)
        {
                return exception.InnerException is SqlException sqlEx
                        && (sqlEx.Number == PersistenceConstants.SQL_UNIQUE_INDEX_VIOLATION
                                || sqlEx.Number == PersistenceConstants.SQL_PRIMARY_KEY_VIOLATION);
        }
}


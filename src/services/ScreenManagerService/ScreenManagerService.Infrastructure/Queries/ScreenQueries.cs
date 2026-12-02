using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces.Queries;
using ScreenManagerService.Application.Options;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.ValueObjects;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Infrastructure.Persistence;

namespace ScreenManagerService.Infrastructure.Queries;

/// <summary>
/// Read-only <see cref="IScreenQueries"/> implementation calculating effective presence dynamically from
/// <see cref="Screen.LastHeartbeatUtc"/>.
/// </summary>
/// <remarks>
/// Non-standard presence calculation: Computes effective <see cref="ScreenPresenceStatus"/> dynamically from
/// <see cref="Screen.LastHeartbeatUtc"/> and <see cref="ScreenManagerOptions.HeartbeatTimeoutSeconds"/> at query time
/// instead of trusting the persisted <see cref="Screen.PresenceStatus"/> column alone.
/// <para>
/// What we gain (Pros): Read endpoints and presence filters never display stale <c>Online</c> status during the window
/// between a missed heartbeat and the next <see cref="BackgroundServices.ScreenHealthMonitorWorker"/> sweep.
/// What we lose (Cons): Presence filter predicates evaluate <c>LastHeartbeatUtc &gt;= onlineCutoff</c> rather than
/// querying the persisted <c>PresenceStatus</c> column directly, and callers must pass consistent timeout options.
/// </para>
/// </remarks>
public sealed class ScreenQueries : IScreenQueries
{
        /// <summary>Upper bound enforced on <c>pageSize</c> to prevent unbounded result sets.</summary>
        private const int MAX_PAGE_SIZE = 200;

        /// <summary>Read-only EF Core context queried with <c>AsNoTracking()</c>.</summary>
        private readonly ScreenManagerDbContext _dbContext;

        /// <summary>Options supplying <see cref="ScreenManagerOptions.HeartbeatTimeoutSeconds"/> for effective presence math.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Abstracted UTC clock used to evaluate heartbeat expiration consistently in production and tests.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenQueries"/>.
        /// </summary>
        /// <param name="dbContext">The EF Core database context used for read-only <c>AsNoTracking()</c> queries.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> heartbeat timeout settings.</param>
        /// <param name="timeProvider">Clock used to compute the current online cutoff timestamp.</param>
        public ScreenQueries(
                ScreenManagerDbContext dbContext,
                IOptions<ScreenManagerOptions> options,
                TimeProvider timeProvider)
        {
                this._dbContext = dbContext;
                this._options = options;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Lists registered screens with optional registration, effective presence, and text search filters plus pagination.
        /// </summary>
        /// <remarks>
        /// Clamps <paramref name="page"/> to at least <c>1</c>, defaults non-positive <paramref name="pageSize"/> to <c>50</c>,
        /// caps <paramref name="pageSize"/> at <see cref="MAX_PAGE_SIZE"/>, and orders deterministically by <see cref="Screen.NodeId"/>.
        /// </remarks>
        /// <param name="registrationStatus">Optional case-insensitive <see cref="ScreenRegistrationStatus"/> filter; unrecognized values are ignored.</param>
        /// <param name="presenceStatus">Optional case-insensitive <see cref="ScreenPresenceStatus"/> filter evaluated against <c>LastHeartbeatUtc</c>; unrecognized values are ignored.</param>
        /// <param name="search">Optional case-sensitive/collation-dependent substring matched against <c>NodeId</c>, <c>Name</c>, <c>Location</c>, and <c>MacAddress</c>.</param>
        /// <param name="page">1-based page index.</param>
        /// <param name="pageSize">Requested page size (clamped to <c>1..200</c>; non-positive defaults to <c>50</c>).</param>
        /// <param name="cancellationToken">Token used to cancel the SQL count and page queries.</param>
        /// <returns>A <see cref="PagedDto{T}"/> of <see cref="ScreenDto"/> items and total matching count.</returns>
        public async Task<PagedDto<ScreenDto>> ListScreensAsync(
                string? registrationStatus,
                string? presenceStatus,
                string? search,
                int page,
                int pageSize,
                CancellationToken cancellationToken = default)
        {
                // Normalize pagination bounds defensively before computing Skip/Take offsets.
                int normalizedPage = page < 1 ? 1 : page;
                int normalizedSize = pageSize < 1 ? 50 : Math.Min(val1: pageSize, val2: MAX_PAGE_SIZE);

                // Compute a single utcNow snapshot so SQL filtering and DTO mapping use the exact same online cutoff.
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();
                TimeSpan timeout = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatTimeoutSeconds);
                DateTimeOffset onlineCutoff = utcNow.Subtract(value: timeout);

                // AsNoTracking disables change-tracker snapshots because this endpoint only projects read DTOs.
                IQueryable<Screen> query = this._dbContext.Screens.AsNoTracking();
                query = ApplyFilters(
                        query: query,
                        registrationStatus: registrationStatus,
                        presenceStatus: presenceStatus,
                        search: search,
                        onlineCutoff: onlineCutoff);

                int totalCount = await query.CountAsync(cancellationToken: cancellationToken);

                // Order by NodeId before Skip/Take so SQL Server pagination remains stable across pages.
                List<Screen> entities = await query
                        .OrderBy(keySelector: s => s.NodeId)
                        .Skip(count: (normalizedPage - 1) * normalizedSize)
                        .Take(count: normalizedSize)
                        .ToListAsync(cancellationToken: cancellationToken);

                IReadOnlyList<ScreenDto> items = entities
                        .Select(selector: s => ToScreenDto(entity: s, utcNow: utcNow, heartbeatTimeout: timeout))
                        .ToList();

                return new PagedDto<ScreenDto>(
                        Items: items,
                        Page: normalizedPage,
                        PageSize: normalizedSize,
                        TotalCount: totalCount);
        }

        /// <summary>
        /// Retrieves full screen details and dynamically computed presence status for <paramref name="screenId"/>.
        /// </summary>
        /// <param name="screenId">The unique screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>The mapped <see cref="ScreenDto"/>, or <see langword="null"/> if no matching screen exists.</returns>
        public async Task<ScreenDto?> GetScreenAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                Screen? entity = await this._dbContext.Screens
                        .AsNoTracking()
                        .FirstOrDefaultAsync(predicate: s => s.ScreenId == screenId, cancellationToken: cancellationToken);

                if (entity is null)
                {
                        return null;
                }

                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();
                TimeSpan timeout = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatTimeoutSeconds);
                return ToScreenDto(entity: entity, utcNow: utcNow, heartbeatTimeout: timeout);
        }

        /// <summary>
        /// Retrieves lightweight network endpoint and effective presence metadata for <paramref name="screenId"/>.
        /// </summary>
        /// <param name="screenId">The unique screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>The mapped <see cref="ScreenEndpointDto"/>, or <see langword="null"/> if not found.</returns>
        public async Task<ScreenEndpointDto?> GetScreenEndpointAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                Screen? entity = await this._dbContext.Screens
                        .AsNoTracking()
                        .FirstOrDefaultAsync(predicate: s => s.ScreenId == screenId, cancellationToken: cancellationToken);

                return entity is null ? null : this.ToEndpointDto(entity: entity);
        }

        /// <summary>
        /// Retrieves lightweight network endpoint metadata by normalizing and matching <paramref name="macAddress"/>.
        /// </summary>
        /// <remarks>
        /// Normalizes colon, hyphen, or plain-hex MAC inputs via <see cref="MacAddress.Parse"/> so the equality check
        /// aligns with the canonical <c>AA:BB:CC:DD:EE:FF</c> values indexed in <c>IX_Screens_MacAddress</c>.
        /// </remarks>
        /// <param name="macAddress">Raw MAC address in colon, hyphen, or plain 12-hex format.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>The mapped <see cref="ScreenEndpointDto"/>, or <see langword="null"/> if no screen matches.</returns>
        /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when <paramref name="macAddress"/> is not a valid 12-hex IEEE 802 MAC address.</exception>
        public async Task<ScreenEndpointDto?> GetScreenEndpointByMacAsync(string macAddress, CancellationToken cancellationToken = default)
        {
                // Canonicalize before querying so SQL Server can seek IX_Screens_MacAddress with exact equality.
                string normalizedMac = MacAddress.Parse(rawMac: macAddress).Value;
                Screen? entity = await this._dbContext.Screens
                        .AsNoTracking()
                        .FirstOrDefaultAsync(predicate: s => s.MacAddress == normalizedMac, cancellationToken: cancellationToken);

                return entity is null ? null : this.ToEndpointDto(entity: entity);
        }

        /// <summary>
        /// Retrieves the current lifecycle status of a queued command scoped to <paramref name="screenId"/>.
        /// </summary>
        /// <param name="screenId">The owning screen identifier (prevents cross-screen command enumeration).</param>
        /// <param name="commandId">The command identifier to inspect.</param>
        /// <param name="cancellationToken">Token used to cancel the database query.</param>
        /// <returns>The mapped <see cref="ScreenCommandDto"/>, or <see langword="null"/> if not found for that screen.</returns>
        public async Task<ScreenCommandDto?> GetCommandStatusAsync(
                Guid screenId,
                Guid commandId,
                CancellationToken cancellationToken = default)
        {
                // Filter by both ScreenId and CommandId so a screen token can never probe another screen's command history.
                ScreenCommand? entity = await this._dbContext.ScreenCommands
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                                predicate: c => c.ScreenId == screenId && c.CommandId == commandId,
                                cancellationToken: cancellationToken);

                return entity is null
                        ? null
                        : new ScreenCommandDto(
                                CommandId: entity.CommandId,
                                ScreenId: entity.ScreenId,
                                CommandType: entity.CommandType,
                                HttpMethod: entity.HttpMethod,
                                TargetPath: entity.TargetPath,
                                PayloadJson: entity.PayloadJson,
                                HeadersJson: entity.HeadersJson,
                                Status: entity.Status.ToString(),
                                ResultMessage: entity.ResultMessage,
                                CreatedAtUtc: entity.CreatedAtUtc,
                                ExpiresAtUtc: entity.ExpiresAtUtc,
                                DispatchedAtUtc: entity.DispatchedAtUtc,
                                AcknowledgedAtUtc: entity.AcknowledgedAtUtc,
                                IsForced: entity.IsForced);
        }

        /// <summary>
        /// Projects a <see cref="Screen"/> aggregate to a <see cref="ScreenDto"/> with dynamically resolved presence.
        /// </summary>
        /// <param name="entity">The source <see cref="Screen"/> entity.</param>
        /// <param name="utcNow">The current UTC timestamp used to evaluate heartbeat expiration.</param>
        /// <param name="heartbeatTimeout">The maximum elapsed time since the last heartbeat before reporting offline.</param>
        /// <returns>A populated <see cref="ScreenDto"/>.</returns>
        private static ScreenDto ToScreenDto(Screen entity, DateTimeOffset utcNow, TimeSpan heartbeatTimeout)
        {
                ScreenPresenceStatus effectivePresence = entity.ResolveEffectivePresence(utcNow: utcNow, heartbeatTimeout: heartbeatTimeout);

                ScreenSpecsDto specsDto = new ScreenSpecsDto(
                        ResolutionWidth: entity.Specs.ResolutionWidth,
                        ResolutionHeight: entity.Specs.ResolutionHeight,
                        Orientation: entity.Specs.Orientation,
                        OsInfo: entity.Specs.OsInfo,
                        AppVersion: entity.Specs.AppVersion,
                        MetadataJson: entity.Specs.MetadataJson);

                return new ScreenDto(
                        ScreenId: entity.ScreenId,
                        NodeId: entity.NodeId,
                        MacAddress: entity.MacAddress,
                        Name: entity.Name,
                        Location: entity.Location,
                        RegistrationStatus: entity.RegistrationStatus.ToString(),
                        PresenceStatus: effectivePresence.ToString(),
                        PublicIpAddress: entity.PublicIpAddress,
                        LocalIpAddress: entity.LocalIpAddress,
                        ReachableBaseUrl: entity.ReachableBaseUrl,
                        Specs: specsDto,
                        LastHeartbeatUtc: entity.LastHeartbeatUtc,
                        CreatedAtUtc: entity.CreatedAtUtc,
                        UpdatedAtUtc: entity.UpdatedAtUtc,
                        ApprovedAtUtc: entity.ApprovedAtUtc,
                        RevokedAtUtc: entity.RevokedAtUtc,
                        CanAcceptChanges: entity.CanAcceptChanges,
                        ReadinessUpdatedAtUtc: entity.ReadinessUpdatedAtUtc);
        }

        /// <summary>
        /// Maps a <see cref="Screen"/> entity to <see cref="ScreenEndpointDto"/> with effective presence resolution.
        /// </summary>
        /// <param name="entity">The untracked <see cref="Screen"/> entity loaded from SQL Server.</param>
        /// <returns>A lightweight <see cref="ScreenEndpointDto"/> containing IPs, base URL, and effective status.</returns>
        private ScreenEndpointDto ToEndpointDto(Screen entity)
        {
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();
                TimeSpan timeout = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatTimeoutSeconds);
                ScreenPresenceStatus effectivePresence = entity.ResolveEffectivePresence(utcNow: utcNow, heartbeatTimeout: timeout);

                return new ScreenEndpointDto(
                        ScreenId: entity.ScreenId,
                        NodeId: entity.NodeId,
                        MacAddress: entity.MacAddress,
                        PublicIpAddress: entity.PublicIpAddress,
                        LocalIpAddress: entity.LocalIpAddress,
                        ReachableBaseUrl: entity.ReachableBaseUrl,
                        PresenceStatus: effectivePresence.ToString(),
                        RegistrationStatus: entity.RegistrationStatus.ToString(),
                        LastHeartbeatUtc: entity.LastHeartbeatUtc);
        }

        /// <summary>
        /// Composes EF Core <see cref="IQueryable{T}"/> predicates for registration status, effective presence, and text search.
        /// </summary>
        /// <param name="query">Base untracked <see cref="Screen"/> query.</param>
        /// <param name="registrationStatus">Optional registration enum name filter.</param>
        /// <param name="presenceStatus">Optional presence enum name filter.</param>
        /// <param name="search">Optional search term matched across identifying fields.</param>
        /// <param name="onlineCutoff">Earliest <see cref="Screen.LastHeartbeatUtc"/> considered currently online.</param>
        /// <returns>The filtered <see cref="IQueryable{T}"/> ready for SQL translation.</returns>
        private static IQueryable<Screen> ApplyFilters(
                IQueryable<Screen> query,
                string? registrationStatus,
                string? presenceStatus,
                string? search,
                DateTimeOffset onlineCutoff)
        {
                // Ignore unrecognized enum filter strings instead of failing so UI queries remain resilient.
                if (!string.IsNullOrWhiteSpace(value: registrationStatus)
                        && Enum.TryParse<ScreenRegistrationStatus>(value: registrationStatus, ignoreCase: true, result: out ScreenRegistrationStatus regFilter))
                {
                        query = query.Where(predicate: s => s.RegistrationStatus == regFilter);
                }

                if (!string.IsNullOrWhiteSpace(value: presenceStatus)
                        && Enum.TryParse<ScreenPresenceStatus>(value: presenceStatus, ignoreCase: true, result: out ScreenPresenceStatus presFilter))
                {
                        // Evaluate effective presence from LastHeartbeatUtc in SQL so list filters match DTO presence
                        // even between ScreenHealthMonitorWorker background sweeps (>= onlineCutoff is the exact complement
                        // of the worker's < cutoffUtc sweep). Any non-Online enum value resolves through the offline branch.
                        query = presFilter == ScreenPresenceStatus.Online
                                ? query.Where(predicate: s => s.RegistrationStatus == ScreenRegistrationStatus.Approved
                                        && s.LastHeartbeatUtc != null
                                        && s.LastHeartbeatUtc >= onlineCutoff)
                                : query.Where(predicate: s => s.RegistrationStatus != ScreenRegistrationStatus.Approved
                                        || s.LastHeartbeatUtc == null
                                        || s.LastHeartbeatUtc < onlineCutoff);
                }

                if (!string.IsNullOrWhiteSpace(value: search))
                {
                        // EF Core translates string.Contains into SQL LIKE '%term%' (collation-dependent).
                        string term = search.Trim();
                        query = query.Where(predicate: s => s.NodeId.Contains(term)
                                || (s.Name != null && s.Name.Contains(term))
                                || (s.Location != null && s.Location.Contains(term))
                                || (s.MacAddress != null && s.MacAddress.Contains(term)));
                }

                return query;
        }
}


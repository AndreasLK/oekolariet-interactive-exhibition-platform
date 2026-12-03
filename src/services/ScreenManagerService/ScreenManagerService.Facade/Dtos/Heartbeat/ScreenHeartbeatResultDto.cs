namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Application-layer result returned to an authenticated screen after recording its heartbeat pulse.
/// </summary>
/// <remarks>
/// Screens inspect <paramref name="PendingCommands"/> on each heartbeat to execute queued off-LAN commands,
/// and may compare <paramref name="ServerTimeUtc"/> against local time to detect clock drift.
/// <para>
/// Non-standard heartbeat multiplexing: Piggybacks queued command delivery, readiness confirmation, and authoritative
/// server time onto the heartbeat response instead of requiring separate polling or push-channel endpoints.
/// What we gain (Pros): Halves network chatter on exhibition kiosks and works seamlessly behind NAT/firewalls.
/// What we lose (Cons): Command pickup latency for off-LAN screens is bounded by the screen's heartbeat interval.
/// </para>
/// </remarks>
/// <param name="ScreenId">Identifier of the screen whose heartbeat was recorded.</param>
/// <param name="ServerTimeUtc">Authoritative server UTC timestamp when the heartbeat was processed.</param>
/// <param name="PresenceStatus">Effective presence state after the heartbeat (typically <c>"Online"</c>).</param>
/// <param name="PendingCommands">
/// Commands leased to the screen during this heartbeat. When <paramref name="CanAcceptChanges"/> is <see langword="false"/>,
/// only forced commands (<see cref="ScreenCommandDto.IsForced"/>) are returned; normal commands stay queued until ready.
/// </param>
/// <param name="CanAcceptChanges">
/// Effective readiness flag echoed from the heartbeat (<see langword="true"/> when idle and ready for UI/content updates;
/// <see langword="false"/> when busy mid-session).
/// </param>
public sealed record ScreenHeartbeatResultDto(
        Guid ScreenId,
        DateTimeOffset ServerTimeUtc,
        string PresenceStatus,
        IReadOnlyList<ScreenCommandDto> PendingCommands,
        bool CanAcceptChanges = true);


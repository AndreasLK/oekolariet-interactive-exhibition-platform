namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Lightweight network endpoint and presence lookup DTO used for fast IP or MAC address resolution.
/// </summary>
/// <remarks>
/// Returned when callers only need addressing and connectivity state without loading full hardware specs or audit timestamps.
/// <para>
/// What we gain (Pros): Keeps high-frequency MAC/IP endpoint lookups lean by omitting large spec JSON and audit fields.
/// What we lose (Cons): Introduces a second screen read projection alongside <see cref="ScreenDto"/>.
/// </para>
/// </remarks>
/// <param name="ScreenId">Unique server-assigned identifier of the screen.</param>
/// <param name="NodeId">Stable hardware or node identifier reported at enrollment.</param>
/// <param name="MacAddress">Normalized MAC address of the screen, or <see langword="null"/> if unknown.</param>
/// <param name="PublicIpAddress">Most recent proxy/socket-observed public IP, or <see langword="null"/> before any heartbeat.</param>
/// <param name="LocalIpAddress">Most recent self-reported LAN IP, or <see langword="null"/> if not reported.</param>
/// <param name="ReachableBaseUrl">Directly reachable HTTP(S) base URL for LAN forwarding, or <see langword="null"/> when queue-only.</param>
/// <param name="PresenceStatus">Effective connectivity state (<c>"Online"</c> or <c>"Offline"</c>).</param>
/// <param name="RegistrationStatus">Administrative lifecycle state (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>).</param>
/// <param name="LastHeartbeatUtc">UTC timestamp of the last recorded heartbeat, or <see langword="null"/> if never seen.</param>
public sealed record ScreenEndpointDto(
        Guid ScreenId,
        string NodeId,
        string? MacAddress,
        string? PublicIpAddress,
        string? LocalIpAddress,
        string? ReachableBaseUrl,
        string PresenceStatus,
        string RegistrationStatus,
        DateTimeOffset? LastHeartbeatUtc);


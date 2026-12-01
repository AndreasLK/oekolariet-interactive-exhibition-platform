namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Lightweight network endpoint and presence lookup response returned by <c>GET /api/v1/screens/{id}/endpoint</c>
/// (and MAC lookup endpoints).
/// </summary>
/// <remarks>
/// Designed for reverse proxies, gateways, and peer services resolving a screen's IP address or direct forwarding URL
/// without transferring full hardware specs or administrative audit timestamps.
/// <para>
/// What we gain (Pros): Smaller wire payload and narrower data exposure for routing/endpoint lookups.
/// What we lose (Cons): Maintaining a separate projection alongside <see cref="ScreenResponse"/>; callers needing
/// hardware specs or audit timestamps must use <see cref="Clients.IScreenManagerClient.GetScreenAsync"/>.
/// </para>
/// </remarks>
/// <param name="ScreenId">Unique identifier of the screen.</param>
/// <param name="NodeId">Stable node identifier reported at enrollment.</param>
/// <param name="MacAddress">Normalized MAC address of the screen, or <see langword="null"/> if not reported.</param>
/// <param name="PublicIpAddress">Latest proxy/socket-observed public IP address, or <see langword="null"/> before first heartbeat.</param>
/// <param name="LocalIpAddress">Latest self-reported LAN IP address, or <see langword="null"/> if omitted.</param>
/// <param name="ReachableBaseUrl">Directly reachable HTTP(S) base URL on the LAN/VPN, or <see langword="null"/> when queue-only.</param>
/// <param name="PresenceStatus">Effective connectivity state (<c>"Online"</c> or <c>"Offline"</c>).</param>
/// <param name="RegistrationStatus">Administrative lifecycle state (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>).</param>
/// <param name="LastHeartbeatUtc">UTC timestamp of the latest recorded heartbeat, or <see langword="null"/> if the screen has never heartbeated.</param>
public sealed record ScreenEndpointResponse(
        Guid ScreenId,
        string NodeId,
        string? MacAddress,
        string? PublicIpAddress,
        string? LocalIpAddress,
        string? ReachableBaseUrl,
        string PresenceStatus,
        string RegistrationStatus,
        DateTimeOffset? LastHeartbeatUtc);


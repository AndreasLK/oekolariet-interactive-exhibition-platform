using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to record a high-frequency screen heartbeat, update network/specs/readiness state, and dispatch pending commands.
/// </summary>
/// <remarks>
/// Non-standard contract separation: Unlike the SDK wire request (<c>RecordScreenHeartbeatRequest</c> in <c>ScreenManagerService.Sdk</c>),
/// this Facade command carries <paramref name="ScreenId"/> (bound from the route and verified against the caller's token claim) and
/// <paramref name="PublicIpAddress"/> (resolved server-side from proxy headers or the TCP socket).
/// <para>
/// What we gain (Pros): Screens cannot spoof their observed public IP or target another screen's ID in the request body.
/// What we lose (Cons): Two identically named record types across Facade and Sdk that require explicit mapping in the API endpoint.
/// </para>
/// </remarks>
/// <param name="ScreenId">The unique identifier of the screen sending the heartbeat pulse.</param>
/// <param name="PublicIpAddress">Optional public IP observed server-side by the reverse proxy or socket; <see langword="null"/> if unavailable.</param>
/// <param name="LocalIpAddress">Optional LAN IP reported by the screen; <see langword="null"/> to leave unchanged or unreported.</param>
/// <param name="ReachableBaseUrl">Optional directly reachable HTTP(S) base URL on the LAN/VPN; <see langword="null"/> if unreachable directly.</param>
/// <param name="AppVersion">Optional running exhibition app version; <see langword="null"/> to preserve existing version info.</param>
/// <param name="Specs">Optional hardware/software specifications reported by the screen; <see langword="null"/> when unchanged.</param>
/// <param name="AcknowledgedCommandIds">Optional batch of previously dispatched command IDs to acknowledge in the same round-trip; <see langword="null"/> when none.</param>
/// <param name="CanAcceptChanges">
/// Whether the screen is currently idle and ready to accept disruptive changes (<see langword="true"/>)
/// or busy mid-session (<see langword="false"/>). Defaults to <see langword="true"/> for backwards compatibility.
/// </param>
public sealed record RecordScreenHeartbeatRequest(
        Guid ScreenId,
        string? PublicIpAddress,
        string? LocalIpAddress,
        string? ReachableBaseUrl,
        string? AppVersion,
        ScreenSpecsDto? Specs,
        IReadOnlyList<Guid>? AcknowledgedCommandIds,
        bool CanAcceptChanges = true);


namespace ScreenManagerService.Sdk.Models.Screens.Requests;

/// <summary>
/// Wire request payload for <c>POST /api/v1/screens/{id}/heartbeat</c>.
/// </summary>
/// <remarks>
/// Non-standard contract separation: Unlike <c>RecordScreenHeartbeatRequest</c> in <c>ScreenManagerService.Facade</c>,
/// this SDK wire model intentionally omits <c>ScreenId</c> (supplied by the route and verified against the screen's
/// bearer token) and <c>PublicIpAddress</c> (observed server-side from proxy headers or the TCP socket).
/// <para>
/// What we gain (Pros): Screens cannot spoof their observed public IP or submit heartbeats for a different screen ID,
/// and <paramref name="AcknowledgedCommandIds"/> amortizes successful command acks into periodic heartbeats.
/// What we lose (Cons): Two identically named record types exist across Facade and Sdk (mapped explicitly by the API
/// endpoint), and batch acks cannot carry failure flags or result messages. Intentionally resides in
/// <c>Models.Screens.Requests</c>.
/// </para>
/// </remarks>
/// <param name="LocalIpAddress">Optional LAN IP address reported by the screen; <see langword="null"/> to keep existing value.</param>
/// <param name="ReachableBaseUrl">Optional directly reachable HTTP(S) base URL on the LAN or VPN; <see langword="null"/> if unreachable directly.</param>
/// <param name="AppVersion">Optional running exhibition application version; <see langword="null"/> when unchanged.</param>
/// <param name="Specs">Optional hardware and software specifications; <see langword="null"/> when unchanged.</param>
/// <param name="AcknowledgedCommandIds">
/// Optional batch of previously leased command IDs to mark <c>Acknowledged</c> atomically during this heartbeat;
/// <see langword="null"/> when no commands completed since the previous pulse.
/// </param>
/// <param name="CanAcceptChanges">
/// Indicates whether the screen is currently idle and ready to accept disruptive changes (<see langword="true"/>)
/// or busy mid-session (<see langword="false"/>). Defaults to <see langword="true"/> when omitted.
/// </param>
/// <param name="KioskPort">
/// Optional HTTP port where the screen's Kiosk UI is exposed; when <paramref name="ReachableBaseUrl"/> is omitted,
/// ScreenManager combines the observed remote IP with this port to populate <c>ReachableBaseUrl</c>.
/// </param>
public sealed record RecordScreenHeartbeatRequest(
        string? LocalIpAddress,
        string? ReachableBaseUrl,
        string? AppVersion,
        ScreenSpecsContract? Specs,
        IReadOnlyList<Guid>? AcknowledgedCommandIds,
        bool CanAcceptChanges = true,
        int? KioskPort = null);


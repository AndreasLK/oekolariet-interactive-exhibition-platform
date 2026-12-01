namespace ScreenManagerService.Sdk.Models.Screens.Requests;

/// <summary>
/// Wire request payload for <c>POST /api/v1/screens/{id}/commands/{commandId}/ack</c>.
/// </summary>
/// <remarks>
/// Sent by an authenticated screen to report completion or failure of a command received via heartbeat.
/// Route parameters supply <c>screenId</c> and <c>commandId</c> (which are validated against the screen's bearer
/// token claim), whereas the internal Facade command bundles all four properties together.
/// <para>
/// Unlike batch <c>AcknowledgedCommandIds</c> on <see cref="RecordScreenHeartbeatRequest"/>, this explicit endpoint
/// lets a screen report execution failure (<paramref name="Succeeded"/> = <see langword="false"/>) and an optional
/// diagnostic <paramref name="ResultMessage"/>. Intentionally resides in <c>Models.Screens.Requests</c> so SDK
/// callers share one request namespace across all screen endpoints.
/// </para>
/// </remarks>
/// <param name="Succeeded">
/// <see langword="true"/> if the screen executed the command successfully (transitions command to <c>"Acknowledged"</c>);
/// <see langword="false"/> if execution failed (transitions command to <c>"Failed"</c>).
/// </param>
/// <param name="ResultMessage">
/// Optional human-readable execution outcome or error diagnostic to store on the command; <see langword="null"/> when omitted.
/// </param>
public sealed record AcknowledgeScreenCommandRequest(
        bool Succeeded,
        string? ResultMessage);


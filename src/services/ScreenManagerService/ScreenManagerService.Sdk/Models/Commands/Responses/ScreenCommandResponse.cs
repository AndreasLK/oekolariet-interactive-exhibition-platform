namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Wire representation of a queued, dispatched, or completed screen command returned by heartbeat, acknowledgment,
/// and command-status endpoints.
/// </summary>
/// <remarks>
/// Screens receive lists of <see cref="ScreenCommandResponse"/> in <see cref="ScreenHeartbeatResponse.PendingCommands"/>,
/// execute the described operation locally, and acknowledge completion either in the next heartbeat's
/// <c>AcknowledgedCommandIds</c> batch or explicitly via <c>POST /api/v1/screens/{id}/commands/{commandId}/ack</c>.
/// <para>
/// What we gain (Pros): Keeping <paramref name="PayloadJson"/> and <paramref name="HeadersJson"/> as raw JSON strings
/// makes the command relay schema-agnostic across exhibition games and UI updates.
/// What we lose (Cons): Screen runtimes must deserialize <paramref name="HeadersJson"/> and <paramref name="PayloadJson"/>
/// themselves. Intentionally resides in <c>Models.Screens.Responses</c>.
/// </para>
/// </remarks>
/// <param name="CommandId">Unique identifier of the queued command.</param>
/// <param name="ScreenId">Identifier of the screen owning this command.</param>
/// <param name="CommandType">Logical command type (for example, <c>UpdateUi</c> or <c>Reload</c>) dispatched to the screen.</param>
/// <param name="HttpMethod">HTTP method associated with the command (for example, <c>POST</c> or <c>PUT</c>).</param>
/// <param name="TargetPath">Relative target path on the screen's local API.</param>
/// <param name="PayloadJson">Optional serialized JSON request body; <see langword="null"/> when the command has no body.</param>
/// <param name="HeadersJson">Optional JSON-serialized dictionary of forwarded HTTP headers; <see langword="null"/> when none were provided.</param>
/// <param name="Status">
/// Command lifecycle state: <c>"Pending"</c>, <c>"Dispatched"</c>, <c>"Acknowledged"</c>, <c>"Failed"</c>, or <c>"Expired"</c>.
/// </param>
/// <param name="ResultMessage">
/// Optional execution summary or failure reason supplied by the screen on acknowledgment; <see langword="null"/> while
/// unfinished or when omitted.
/// </param>
/// <param name="CreatedAtUtc">UTC timestamp when the command was enqueued.</param>
/// <param name="ExpiresAtUtc">UTC timestamp after which the command expires and is no longer leased to the screen.</param>
/// <param name="DispatchedAtUtc">
/// UTC timestamp when the command was last leased to the screen in a heartbeat; <see langword="null"/> if still <c>"Pending"</c>.
/// </param>
/// <param name="AcknowledgedAtUtc">
/// UTC timestamp when the screen acknowledged execution; <see langword="null"/> until <c>"Acknowledged"</c> or <c>"Failed"</c>.
/// </param>
/// <param name="IsForced">
/// When <see langword="true"/>, indicates the command bypassed the screen's <c>CanAcceptChanges</c> readiness gate.
/// </param>
public sealed record ScreenCommandResponse(
        Guid CommandId,
        Guid ScreenId,
        string CommandType,
        string HttpMethod,
        string TargetPath,
        string? PayloadJson,
        string? HeadersJson,
        string Status,
        string? ResultMessage,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset ExpiresAtUtc,
        DateTimeOffset? DispatchedAtUtc,
        DateTimeOffset? AcknowledgedAtUtc,
        bool IsForced = false);


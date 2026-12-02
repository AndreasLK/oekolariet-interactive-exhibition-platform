namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Wire response payload returned by <c>POST /api/v1/screens/{id}/heartbeat</c>.
/// </summary>
/// <remarks>
/// Screens process <paramref name="PendingCommands"/> in order, execute them locally, and acknowledge them either on the
/// next heartbeat or via <c>POST /api/v1/screens/{id}/commands/{commandId}/ack</c>.
/// <para>
/// What we gain (Pros): Piggybacking leased commands onto the heartbeat response removes the need for a separate
/// polling loop or inbound firewall ports on exhibition screens. What we lose (Cons): Queued delivery latency is
/// bounded by the screen's heartbeat interval. Intentionally resides in <c>Models.Screens.Responses</c>.
/// </para>
/// </remarks>
/// <param name="ScreenId">Identifier of the screen whose heartbeat was accepted.</param>
/// <param name="ServerTimeUtc">Authoritative server UTC timestamp when the heartbeat was processed.</param>
/// <param name="PresenceStatus">Effective presence state after recording the heartbeat (typically <c>"Online"</c>).</param>
/// <param name="PendingCommands">
/// Batch of commands leased to the screen during this heartbeat (empty when nothing is queued).
/// When <paramref name="CanAcceptChanges"/> is <see langword="false"/>, only forced commands (<see cref="ScreenCommandResponse.IsForced"/>)
/// are returned; non-forced commands remain queued until the screen reports <see langword="true"/>.
/// </param>
/// <param name="CanAcceptChanges">
/// Effective readiness flag echoed back to the screen (<see langword="true"/> when idle; <see langword="false"/> when mid-session).
/// </param>
public sealed record ScreenHeartbeatResponse(
        Guid ScreenId,
        DateTimeOffset ServerTimeUtc,
        string PresenceStatus,
        IReadOnlyList<ScreenCommandResponse> PendingCommands,
        bool CanAcceptChanges = true);


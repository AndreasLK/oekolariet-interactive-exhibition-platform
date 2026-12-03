namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to record explicit execution acknowledgment for a queued screen command.
/// </summary>
/// <remarks>
/// Transitions a <c>Pending</c> or <c>Dispatched</c> command to <c>Acknowledged</c> (when <paramref name="Succeeded"/> is <see langword="true"/>)
/// or <c>Failed</c> (when <see langword="false"/>). Unlike the SDK HTTP body (<c>AcknowledgeScreenCommandRequest</c>), this
/// Facade command carries <paramref name="ScreenId"/> and <paramref name="CommandId"/> bound from route parameters by the API layer.
/// <para>
/// What we gain (Pros): Lets screens report immediate failure diagnostics (<paramref name="Succeeded"/> = <see langword="false"/>
/// and <paramref name="ResultMessage"/>) without waiting for the next heartbeat tick, whereas <see cref="RecordScreenHeartbeatRequest.AcknowledgedCommandIds"/>
/// handles lightweight batch success acknowledgments.
/// What we lose (Cons): Requires an extra HTTP round-trip per explicit acknowledgment compared to heartbeat batching.
/// </para>
/// </remarks>
/// <param name="ScreenId">Identifier of the authenticated screen acknowledging the command.</param>
/// <param name="CommandId">Identifier of the command being acknowledged.</param>
/// <param name="Succeeded">
/// <see langword="true"/> if the screen executed the command successfully; <see langword="false"/> if execution failed.
/// </param>
/// <param name="ResultMessage">
/// Optional human-readable execution outcome or error diagnostic reported by the screen; <see langword="null"/> when omitted.
/// </param>
public sealed record AcknowledgeScreenRequest(
        Guid ScreenId,
        Guid CommandId,
        bool Succeeded,
        string? ResultMessage);


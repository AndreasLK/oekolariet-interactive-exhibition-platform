namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to revoke an enrolled screen's bearer credentials and mark it offline.
/// </summary>
/// <remarks>
/// Revoked screens fail token validation, heartbeat requests, and asset streaming immediately, and have their
/// <c>PresenceStatus</c> forced to <c>Offline</c> (while retaining <c>ApprovedAtUtc</c> for audit history) until explicitly
/// re-approved via <see cref="ApproveScreenRequest"/>.
/// </remarks>
/// <param name="ScreenId">Identifier of the screen to revoke.</param>
public sealed record RevokeScreenRequest(Guid ScreenId);


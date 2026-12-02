namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to approve a pending or revoked screen registration.
/// </summary>
/// <remarks>
/// Transitions the screen to <c>Approved</c> (including re-approval from <c>Revoked</c>, which clears <c>RevokedAtUtc</c>),
/// enabling bearer-token authentication, heartbeat ingestion, and command dispatching. Preserves <c>PresenceStatus</c> as
/// <c>Offline</c> until the screen sends a live heartbeat.
/// </remarks>
/// <param name="ScreenId">Identifier of the screen to approve.</param>
public sealed record ApproveScreenRequest(Guid ScreenId);


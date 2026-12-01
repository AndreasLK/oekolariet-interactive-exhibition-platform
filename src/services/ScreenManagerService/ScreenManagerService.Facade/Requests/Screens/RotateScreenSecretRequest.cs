namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to rotate a screen's bearer secret and return the new plaintext secret once.
/// </summary>
/// <remarks>
/// Immediately invalidates the previous secret hash while preserving the screen's current registration status
/// (<c>Pending</c>, <c>Approved</c>, or <c>Revoked</c>).
/// <para>
/// What we gain (Pros): Operators can re-key compromised or uninitialized screens without losing approval status or audit history.
/// What we lose (Cons): Invalidates the prior secret immediately, so an active kiosk must be updated with the new secret out-of-band.
/// </para>
/// </remarks>
/// <param name="ScreenId">Identifier of the screen whose bearer secret is rotated.</param>
public sealed record RotateScreenSecretRequest(Guid ScreenId);


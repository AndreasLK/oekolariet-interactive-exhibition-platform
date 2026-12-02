namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Wire response payload returned by <c>POST /api/v1/screens/{id}/rotate-secret</c>.
/// </summary>
/// <remarks>
/// Rotating a secret immediately invalidates the prior secret hash while preserving the screen's existing
/// <paramref name="RegistrationStatus"/>. Callers must deliver <paramref name="Secret"/> securely to the screen,
/// as it cannot be retrieved again after this response.
/// <para>
/// What we gain (Pros): Lost or compromised credentials can be replaced without re-enrolling or re-approving the screen.
/// What we lose (Cons): Active screen sessions using the prior token fail authentication immediately until updated.
/// </para>
/// </remarks>
/// <param name="ScreenId">Identifier of the screen whose bearer secret was rotated.</param>
/// <param name="NodeId">Stable node identifier of the screen.</param>
/// <param name="RegistrationStatus">
/// Preserved administrative registration status (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>).
/// </param>
/// <param name="Secret">Newly generated one-time plaintext bearer secret for <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> tokens.</param>
public sealed record RotateScreenSecretResponse(
        Guid ScreenId,
        string NodeId,
        string RegistrationStatus,
        string Secret);


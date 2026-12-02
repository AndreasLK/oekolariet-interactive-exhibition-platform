namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Wire response payload returned by <c>POST /api/v1/screens/enroll</c>.
/// </summary>
/// <remarks>
/// Protocol security semantics: <paramref name="Secret"/> is populated ONLY when <paramref name="IsNewRegistration"/>
/// is <see langword="true"/> (HTTP <c>201 Created</c>). Screens must persist that one-time secret locally and combine
/// it with <paramref name="ScreenId"/> as <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> for bearer authentication.
/// Idempotent retries and lost creation races return HTTP <c>200 OK</c> with <paramref name="Secret"/> set to
/// <see langword="null"/> and <paramref name="IsNewRegistration"/> set to <see langword="false"/>.
/// <para>
/// What we gain (Pros): The server only persists a hashed secret and never re-exposes plaintext credentials on replay.
/// What we lose (Cons): If a screen crashes before saving its initial <paramref name="Secret"/>, an administrator must
/// invoke <see cref="Clients.IScreenManagerClient.RotateSecretAsync"/> to issue a replacement.
/// </para>
/// </remarks>
/// <param name="ScreenId">Unique server-assigned identifier of the enrolled screen.</param>
/// <param name="NodeId">Stable node identifier associated with the screen.</param>
/// <param name="RegistrationStatus">
/// Current administrative status (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>).
/// </param>
/// <param name="Secret">
/// One-time plaintext bearer secret when <paramref name="IsNewRegistration"/> is <see langword="true"/>;
/// <see langword="null"/> on idempotent re-enrollment of an existing screen.
/// </param>
/// <param name="IsNewRegistration">
/// <see langword="true"/> if a new screen record was created (<c>201 Created</c>); <see langword="false"/> if an
/// existing screen matched (<c>200 OK</c>).
/// </param>
public sealed record EnrollScreenResponse(
        Guid ScreenId,
        string NodeId,
        string RegistrationStatus,
        string? Secret,
        bool IsNewRegistration);


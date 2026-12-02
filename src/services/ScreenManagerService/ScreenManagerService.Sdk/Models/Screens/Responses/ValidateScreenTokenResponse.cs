namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Wire response payload returned by <c>POST /api/v1/screens/auth/validate</c>.
/// </summary>
/// <remarks>
/// Wire semantics when <paramref name="IsValid"/> is <see langword="false"/>:
/// <list type="bullet">
/// <item><description>Malformed token or unknown screen ID: <paramref name="ScreenId"/>, <paramref name="NodeId"/>, and <paramref name="RegistrationStatus"/> are all <see langword="null"/>.</description></item>
/// <item><description>Known screen ID whose secret failed verification or whose <paramref name="RegistrationStatus"/> is not <c>"Approved"</c>: <paramref name="ScreenId"/>, <paramref name="NodeId"/>, and <paramref name="RegistrationStatus"/> are populated for diagnostics while <paramref name="IsValid"/> stays <see langword="false"/>.</description></item>
/// </list>
/// <para>
/// What we gain (Pros): Trusted peer services (such as <c>ContentService</c>) can distinguish bad secrets from revoked
/// or pending screens in logs without a second API round-trip.
/// What we lose (Cons): Exposes screen identity metadata on invalid tokens, which is why this endpoint is gated by
/// <c>X-Internal-Api-Key</c>.
/// </para>
/// </remarks>
/// <param name="IsValid">
/// <see langword="true"/> only when token syntax is valid, the secret verifies in constant time, and the screen is
/// <c>"Approved"</c>; otherwise <see langword="false"/>.
/// </param>
/// <param name="ScreenId">Resolved screen identifier when the token matched an existing screen record; otherwise <see langword="null"/>.</param>
/// <param name="NodeId">Resolved node identifier when an existing screen matched; otherwise <see langword="null"/>.</param>
/// <param name="RegistrationStatus">
/// Current registration status (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>) when a screen matched; otherwise <see langword="null"/>.
/// </param>
public sealed record ValidateScreenTokenResponse(
        bool IsValid,
        Guid? ScreenId,
        string? NodeId,
        string? RegistrationStatus);


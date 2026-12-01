namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Outcome of constant-time validation for a screen bearer token (<c>scr_&lt;screenId&gt;.&lt;secret&gt;</c>).
/// </summary>
/// <remarks>
/// Wire semantics for <paramref name="IsValid"/> == <see langword="false"/>:
/// <list type="bullet">
/// <item><description>Malformed token or unknown screen ID: <paramref name="ScreenId"/>, <paramref name="NodeId"/>, and <paramref name="RegistrationStatus"/> are all <see langword="null"/>.</description></item>
/// <item><description>Known screen ID with invalid secret or non-<c>Approved</c> status (<c>"Pending"</c>/<c>"Revoked"</c>): <paramref name="ScreenId"/>, <paramref name="NodeId"/>, and <paramref name="RegistrationStatus"/> are populated for diagnostics while <paramref name="IsValid"/> remains <see langword="false"/>.</description></item>
/// </list>
/// <para>
/// What we gain (Pros): Gives internal API auth filters and audit logs clear context on why a known screen was rejected (e.g., pending vs. revoked vs. bad secret).
/// What we lose (Cons): Callers must gate authorization strictly on <paramref name="IsValid"/> and avoid echoing <paramref name="RegistrationStatus"/> to untrusted clients.
/// </para>
/// </remarks>
/// <param name="IsValid">
/// <see langword="true"/> only when the token syntax is valid, the secret hash matches in constant time,
/// and the screen's registration status is <c>"Approved"</c>.
/// </param>
/// <param name="ScreenId">Resolved screen identifier when the token parsed to an existing screen; otherwise <see langword="null"/>.</param>
/// <param name="NodeId">Resolved screen node identifier when an existing screen matched; otherwise <see langword="null"/>.</param>
/// <param name="RegistrationStatus">
/// Current registration status (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>) when a screen matched; otherwise <see langword="null"/>.
/// </param>
public sealed record ScreenTokenValidationDto(
        bool IsValid,
        Guid? ScreenId,
        string? NodeId,
        string? RegistrationStatus);


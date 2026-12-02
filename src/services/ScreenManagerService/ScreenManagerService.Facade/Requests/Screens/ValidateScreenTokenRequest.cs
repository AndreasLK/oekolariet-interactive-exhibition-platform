namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to validate a screen bearer token in constant time.
/// </summary>
/// <remarks>
/// Accepts either a raw <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> token or an <c>Authorization</c>-style value prefixed
/// with <c>Bearer </c>; malformed or unknown tokens return <c>IsValid = false</c> after a dummy hash comparison to
/// avoid timing side-channels.
/// <para>
/// What we gain (Pros): Constant-time verification prevents attackers from probing valid <c>ScreenId</c> values via response timing.
/// What we lose (Cons): Malformed or missing-screen tokens still incur one SHA-256 and fixed-time byte comparison.
/// </para>
/// </remarks>
/// <param name="Token">The screen bearer token to verify.</param>
public sealed record ValidateScreenTokenRequest(string Token);


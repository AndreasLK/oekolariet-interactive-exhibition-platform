namespace ScreenManagerService.Sdk.Models.Screens.Requests;

/// <summary>
/// Wire request payload for <c>POST /api/v1/screens/auth/validate</c>.
/// </summary>
/// <remarks>
/// Internal service-to-service endpoint protected by <c>X-Internal-Api-Key</c>; callers using
/// <see cref="Clients.IScreenManagerClient.ValidateTokenAsync"/> pass the raw token string directly and let
/// <see cref="Clients.ScreenManagerClient"/> construct this request and attach the configured key header.
/// <para>
/// Security warning: Reserved for trusted backend callers (such as <c>ContentService</c>). Never call this endpoint
/// from browser-hosted Blazor WebAssembly clients, which cannot keep <c>InternalApiKey</c> secret.
/// </para>
/// </remarks>
/// <param name="Token">
/// Screen bearer token to validate (<c>scr_&lt;screenId&gt;.&lt;secret&gt;</c>, optionally prefixed with <c>Bearer </c>).
/// </param>
public sealed record ValidateScreenTokenRequest(string Token);


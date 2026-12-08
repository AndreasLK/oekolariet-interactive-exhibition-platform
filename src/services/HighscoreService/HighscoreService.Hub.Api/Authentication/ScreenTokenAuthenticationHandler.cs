using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Exceptions;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace HighscoreService.Hub.Api.Authentication
{
        /// <summary>
        /// Authenticates exhibition screen servers presenting <c>Bearer scr_&lt;screenId&gt;.&lt;secret&gt;</c> tokens
        /// by delegating token verification to <c>ScreenManagerService</c>.
        /// </summary>
        /// <remarks>
        /// Screen enrollment, approval, secret rotation, and revocation live in a single authority
        /// (<c>ScreenManagerService</c>) so operators approve or revoke each kiosk once.
        /// </remarks>
        public sealed class ScreenTokenAuthenticationHandler(
                IOptionsMonitor<AuthenticationSchemeOptions> options,
                ILoggerFactory logger,
                UrlEncoder encoder,
                IScreenManagerClient screenManagerClient)
                : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
        {
                /// <summary>
                /// Authentication scheme name for enrolled exhibition screens.
                /// </summary>
                public const string SCHEME_NAME = "ScreenToken";

                /// <summary>
                /// Token prefix distinguishing screen bearer credentials from AuthService JWTs.
                /// </summary>
                public const string TOKEN_PREFIX = "scr_";

                private const string ROLE_SCREEN = "Screen";

                private readonly IScreenManagerClient _screenManagerClient = screenManagerClient;

                /// <inheritdoc />
                protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
                {
                        // Ignore requests without a 'Bearer scr_...' token so JWT bearer auth can handle user tokens.
                        if (!AuthenticationHeaderValue.TryParse(this.Request.Headers.Authorization, out AuthenticationHeaderValue? header)
                                || !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                                || string.IsNullOrWhiteSpace(header.Parameter)
                                || !header.Parameter.StartsWith(TOKEN_PREFIX, StringComparison.Ordinal))
                        {
                                return AuthenticateResult.NoResult();
                        }

                        // Delegate token verification to ScreenManagerService so approval and revocation stay centralized.
                        ValidateScreenTokenResponse validation;
                        try
                        {
                                validation = await this._screenManagerClient.ValidateTokenAsync(
                                        token: header.Parameter,
                                        cancellationToken: this.Context.RequestAborted);
                        }
                        catch (Exception ex) when (ex is ScreenManagerApiException or HttpRequestException or TaskCanceledException)
                        {
                                this.Logger.LogWarning(
                                        exception: ex,
                                        message: "Failed to validate screen bearer token with ScreenManagerService.");
                                return AuthenticateResult.Fail("Screen token validation is temporarily unavailable.");
                        }

                        if (!validation.IsValid || validation.ScreenId is null || string.IsNullOrWhiteSpace(validation.NodeId))
                        {
                                return AuthenticateResult.Fail("Screen is not registered or not approved.");
                        }

                        // Issue an authenticated principal carrying only the Screen role.
                        Claim[] claims =
                        [
                                new Claim(ClaimTypes.NameIdentifier, validation.ScreenId.Value.ToString()),
                                new Claim(ClaimTypes.Name, validation.NodeId),
                                new Claim(ClaimTypes.Role, ROLE_SCREEN)
                        ];

                        ClaimsIdentity identity = new(claims, SCHEME_NAME);
                        AuthenticationTicket ticket = new(new ClaimsPrincipal(identity), SCHEME_NAME);
                        return AuthenticateResult.Success(ticket);
                }
        }
}

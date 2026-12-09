using AuthService.Application.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
        private const string REFRESH_COOKIE_NAME =
                "__Host-oekolariet-refresh";

        private const string CSRF_HEADER_NAME =
                "X-Oekolariet-CSRF";

        private const string CSRF_HEADER_VALUE = "1";

        private readonly LoginUseCase _loginUseCase;
        private readonly RefreshSessionUseCase _refreshSessionUseCase;
        private readonly LogoutSessionUseCase _logoutSessionUseCase;


        public AuthController(
                LoginUseCase loginUseCase,
                RefreshSessionUseCase refreshSessionUseCase,
                LogoutSessionUseCase logoutSessionUseCase)
        {
                ArgumentNullException.ThrowIfNull(loginUseCase);
                ArgumentNullException.ThrowIfNull(refreshSessionUseCase);
                ArgumentNullException.ThrowIfNull(logoutSessionUseCase);

                // DI: The controller delegates business logic to Application.
                this._loginUseCase = loginUseCase;
                this._refreshSessionUseCase = refreshSessionUseCase;
                this._logoutSessionUseCase = logoutSessionUseCase;
        }


        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> LoginAsync(
                [FromBody] LoginRequest request,
                CancellationToken cancellationToken)
        {
                // Prevent caching of authentication responses.
                this.Response.Headers.CacheControl = "no-store";

                // Application handles authentication and session creation.
                LoginResult? result = await this._loginUseCase.ExecuteAsync(
                        request,
                        cancellationToken);

                if (result is null)
                {
                        return this.Unauthorized();
                }

                this.AppendRefreshCookie(
                        refreshToken: result.RefreshToken,
                        sessionExpiresAtUtc: result.SessionExpiresAtUtc);

                return this.Ok(new LoginResponse(
                        AccessToken: result.AccessToken.Value,
                        ExpiresAtUtc: result.AccessToken.ExpiresAtUtc));
        }


        [AllowAnonymous]
        [HttpPost("refresh")]
        public async Task<ActionResult<RefreshResponse>> RefreshAsync(
                CancellationToken cancellationToken)
        {
                this.Response.Headers.CacheControl = "no-store";

                // CSRF protection: Require a non-simple browser request.
                if (!this.HasRequiredCsrfHeader())
                {
                        return this.StatusCode(
                                statusCode: StatusCodes.Status403Forbidden);
                }

                // Read the refresh token exclusively from the secure cookie.
                if (!this.Request.Cookies.TryGetValue(
                        key: REFRESH_COOKIE_NAME,
                        value: out string? refreshToken)
                        || string.IsNullOrWhiteSpace(refreshToken))
                {
                        return this.Unauthorized();
                }

                // Application owns rotation, replay detection and persistence.
                RefreshResult? result =
                        await this._refreshSessionUseCase.ExecuteAsync(
                                refreshToken: refreshToken,
                                cancellationToken: cancellationToken);

                if (result is null)
                {
                        return this.Unauthorized();
                }

                // Replace the cookie only after successful token rotation.
                this.AppendRefreshCookie(
                        refreshToken: result.RefreshToken,
                        sessionExpiresAtUtc: result.SessionExpiresAtUtc);

                return this.Ok(new RefreshResponse(
                        AccessToken: result.AccessToken.Value,
                        ExpiresAtUtc: result.AccessToken.ExpiresAtUtc));
        }


        [AllowAnonymous]
        [HttpPost("logout")]
        public async Task<IActionResult> LogoutAsync(
                CancellationToken cancellationToken)
        {
                this.Response.Headers.CacheControl = "no-store";

                // Security: Protect cookie-based logout against CSRF.
                if (!this.HasRequiredCsrfHeader())
                {
                        return this.StatusCode(
                                statusCode: StatusCodes.Status403Forbidden);
                }

                this.Request.Cookies.TryGetValue(
                        key: REFRESH_COOKIE_NAME,
                        value: out string? refreshToken);

                // Application handles revocation, idempotency and concurrency.
                await this._logoutSessionUseCase.ExecuteAsync(
                        refreshToken: refreshToken ?? string.Empty,
                        cancellationToken: cancellationToken);

                // Clear the cookie only after successful logout processing.
                this.Response.Cookies.Delete(
                        key: REFRESH_COOKIE_NAME,
                        options: CreateRefreshCookieOptions());

                // Idempotency: Logout returns no content, even without a session.
                return this.NoContent();
        }


        private bool HasRequiredCsrfHeader()
        {
                // Custom headers require preflight for cross-origin requests.
                return this.Request.Headers.TryGetValue(
                                CSRF_HEADER_NAME,
                                out var header)
                        && header.Count == 1
                        && header[0] == CSRF_HEADER_VALUE;
        }


        private void AppendRefreshCookie(
                string refreshToken,
                DateTimeOffset sessionExpiresAtUtc)
        {
                CookieOptions options = CreateRefreshCookieOptions();

                // Rotation preserves the session's absolute expiration.
                options.Expires = sessionExpiresAtUtc;

                this.Response.Cookies.Append(
                        key: REFRESH_COOKIE_NAME,
                        value: refreshToken,
                        options: options);
        }


        private static CookieOptions CreateRefreshCookieOptions()
        {
                // DRY: Login, refresh and logout share one cookie policy.
                return new CookieOptions
                {
                        HttpOnly = true,
                        Secure = true,
                        SameSite = SameSiteMode.Strict,
                        Path = "/"
                };
        }
}


// API contracts expose access tokens, never raw refresh tokens.
public sealed record LoginResponse(
        string AccessToken,
        DateTimeOffset ExpiresAtUtc);

public sealed record RefreshResponse(
        string AccessToken,
        DateTimeOffset ExpiresAtUtc);

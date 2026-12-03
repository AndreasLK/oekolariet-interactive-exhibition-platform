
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

        private readonly LoginUseCase _loginUseCase;

        public AuthController(LoginUseCase loginUseCase)
        {
                ArgumentNullException.ThrowIfNull(loginUseCase);

                this._loginUseCase = loginUseCase;
        }

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> LoginAsync(
            [FromBody] LoginRequest request,
            CancellationToken cancellationToken)
        {
                // Application handles authentication and session creation.
                LoginResult? result = await this._loginUseCase.ExecuteAsync(
                    request,
                    cancellationToken);

                if (result is null)
                {
                        return this.Unauthorized();
                }

                // Never expose the refresh token to JavaScript.
                this.Response.Cookies.Append(
                    key: REFRESH_COOKIE_NAME,
                    value: result.RefreshToken,
                    options: new CookieOptions
                    {
                            HttpOnly = true,
                            Secure = true,
                            SameSite = SameSiteMode.Strict,
                            Path = "/",
                            Expires = result.SessionExpiresAtUtc
                    });

                // Prevent caching of authentication responses.
                this.Response.Headers.CacheControl = "no-store";

                return this.Ok(new LoginResponse(
                    AccessToken: result.AccessToken.Value,
                    ExpiresAtUtc: result.AccessToken.ExpiresAtUtc));
        }
}

// API contract: Only the short-lived access token is returned as JSON.
public sealed record LoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc);

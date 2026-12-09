using System.Security.Claims;
using System.Text.Encodings.Web;
using HighscoreService.Hub.Api.Authentication;
using HighscoreService.Tests.TestDoubles;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HighscoreService.Tests.Hub
{
        /// <summary>
        /// Unit tests for <see cref="ScreenTokenAuthenticationHandler"/> delegation to <c>ScreenManagerService</c>.
        /// </summary>
        public sealed class ScreenTokenAuthenticationHandlerTests
        {
                /// <summary>
                /// Verifies non-<c>scr_</c> Bearer tokens return <see cref="AuthenticateResult.NoResult"/> so JWT auth can run.
                /// </summary>
                [Fact]
                public async Task HandleAuthenticateAsync_ReturnsNoResult_ForJwtBearerToken()
                {
                        // Arrange
                        ScreenTokenAuthenticationHandler handler = await CreateHandlerAsync(
                                new StubScreenManagerClient(),
                                authorizationHeader: "Bearer eyJhbGciOiJIUzI1NiJ9.payload.sig");

                        // Act
                        AuthenticateResult result = await handler.AuthenticateAsync();

                        // Assert
                        Assert.True(result.None);
                }

                /// <summary>
                /// Verifies an approved screen token authenticates with the <c>Screen</c> role,
                /// while invalid, revoked, or unreachable-ScreenManager tokens fail cleanly.
                /// </summary>
                [Fact]
                public async Task HandleAuthenticateAsync_DelegatesValidationAndRevocationToScreenManager()
                {
                        // Arrange
                        Guid screenId = Guid.CreateVersion7();
                        string validToken = $"scr_{screenId}.valid-screen-secret-123456";
                        StubScreenManagerClient screenManager = new();
                        screenManager.AllowToken(token: validToken, screenId: screenId, nodeId: "kiosk-01");

                        // Act 1: Approved + valid secret -> Succeeds with Screen role.
                        ScreenTokenAuthenticationHandler validHandler = await CreateHandlerAsync(
                                screenManager,
                                authorizationHeader: $"Bearer {validToken}");
                        AuthenticateResult validResult = await validHandler.AuthenticateAsync();

                        Assert.True(validResult.Succeeded);
                        Assert.Equal("Screen", validResult.Principal?.FindFirstValue(ClaimTypes.Role));
                        Assert.Equal("kiosk-01", validResult.Principal?.Identity?.Name);

                        // Act 2: Wrong secret -> Fails.
                        ScreenTokenAuthenticationHandler wrongSecretHandler = await CreateHandlerAsync(
                                screenManager,
                                authorizationHeader: $"Bearer scr_{screenId}.wrong-secret-123456");
                        AuthenticateResult wrongSecretResult = await wrongSecretHandler.AuthenticateAsync();
                        Assert.False(wrongSecretResult.Succeeded);

                        // Act 3: Revoked screen -> Fails immediately.
                        screenManager.RevokeToken(token: validToken);
                        ScreenTokenAuthenticationHandler revokedHandler = await CreateHandlerAsync(
                                screenManager,
                                authorizationHeader: $"Bearer {validToken}");
                        AuthenticateResult revokedResult = await revokedHandler.AuthenticateAsync();
                        Assert.False(revokedResult.Succeeded);

                        // Act 4: ScreenManager unreachable -> Fails cleanly without throwing.
                        screenManager.SetValidationException(new HttpRequestException("ScreenManager unreachable"));
                        ScreenTokenAuthenticationHandler outageHandler = await CreateHandlerAsync(
                                screenManager,
                                authorizationHeader: $"Bearer {validToken}");
                        AuthenticateResult outageResult = await outageHandler.AuthenticateAsync();
                        Assert.False(outageResult.Succeeded);
                        Assert.NotNull(outageResult.Failure);
                }

                private static async Task<ScreenTokenAuthenticationHandler> CreateHandlerAsync(
                        StubScreenManagerClient screenManagerClient,
                        string authorizationHeader)
                {
                        // Initialize the ASP.NET Core AuthenticationHandler with a synthetic HttpContext.
                        IOptionsMonitor<AuthenticationSchemeOptions> options = new StaticOptionsMonitor();
                        ScreenTokenAuthenticationHandler handler = new(
                                options: options,
                                logger: NullLoggerFactory.Instance,
                                encoder: UrlEncoder.Default,
                                screenManagerClient: screenManagerClient);

                        DefaultHttpContext httpContext = new();
                        httpContext.Request.Headers.Authorization = authorizationHeader;

                        await handler.InitializeAsync(
                                new AuthenticationScheme(
                                        ScreenTokenAuthenticationHandler.SCHEME_NAME,
                                        displayName: null,
                                        typeof(ScreenTokenAuthenticationHandler)),
                                httpContext);

                        return handler;
                }
        }
}

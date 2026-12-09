using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using HighscoreService.Facade.Dtos;
using HighscoreService.Hub.Api;
using HighscoreService.Tests.TestDoubles;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using ScreenManagerService.Sdk.Clients;

namespace HighscoreService.Tests.Hub
{
        /// <summary>
        /// End-to-end integration tests verifying Hub JWT auth, delegated <c>ScreenManagerService</c> screen token auth,
        /// and least-privilege endpoint policies.
        /// </summary>
        [Collection(MsSqlHighscoreDatabaseCollection.COLLECTION_NAME)]
        public sealed class HubAuthAndEnrollmentTests(MsSqlHighscoreDatabaseFixture fixture)
        {
                private const string JWT_ISSUER = "Oekolariet.AuthService";
                private const string JWT_AUDIENCE = "Oekolariet.Platform";
                private static readonly string TEST_SIGNING_KEY_BASE64 =
                        Convert.ToBase64String(Encoding.UTF8.GetBytes("test-highscore-jwt-signing-key-at-least-32-bytes!"));

                private readonly MsSqlHighscoreDatabaseFixture _fixture = fixture;

                [Fact]
                public async Task AnonymousRequests_AreBlockedOnProtectedEndpoints_WhilePublicLeaderboardAndHealthRemainOpen()
                {
                        await this._fixture.ResetDatabaseAsync();
                        StubScreenManagerClient screenManager = new();
                        using WebApplicationFactory<HubApiMarker> factory = this.CreateHubFactory(screenManager);
                        using HttpClient client = factory.CreateClient();

                        using HttpResponseMessage health = await client.GetAsync("/api/v1/health", TestContext.Current.CancellationToken);
                        using HttpResponseMessage leaderboard = await client.GetAsync("/api/v1/highscores", TestContext.Current.CancellationToken);
                        using HttpResponseMessage record = await client.PostAsJsonAsync(
                                "/api/v1/highscores",
                                new { Name = "Anon", Age = 10, Score = 100, SenderMacAddress = "AA:BB:CC:DD:EE:01", GameId = Guid.CreateVersion7() },
                                TestContext.Current.CancellationToken);
                        using HttpResponseMessage delete = await client.DeleteAsync($"/api/v1/highscores/{Guid.CreateVersion7()}", TestContext.Current.CancellationToken);
                        using HttpResponseMessage stats = await client.GetAsync("/api/v1/highscores/statistics", TestContext.Current.CancellationToken);
                        using HttpResponseMessage sync = await client.PostAsJsonAsync("/api/v1/highscores/sync/batch", Array.Empty<HighscoreDto>(), TestContext.Current.CancellationToken);

                        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
                        Assert.Equal(HttpStatusCode.OK, leaderboard.StatusCode);
                        Assert.Equal(HttpStatusCode.Unauthorized, record.StatusCode);
                        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
                        Assert.Equal(HttpStatusCode.Unauthorized, stats.StatusCode);
                        Assert.Equal(HttpStatusCode.Unauthorized, sync.StatusCode);
                }

                [Fact]
                public async Task DelegatedScreenTokenAuth_AllowsApprovedScreens_AndRejectsRevokedScreensImmediately()
                {
                        await this._fixture.ResetDatabaseAsync();
                        StubScreenManagerClient screenManager = new();
                        using WebApplicationFactory<HubApiMarker> factory = this.CreateHubFactory(screenManager);
                        using HttpClient client = factory.CreateClient();

                        Guid screenId = Guid.CreateVersion7();
                        string token = $"scr_{screenId}.shared-screen-manager-secret-123456";

                        // 1. Unapproved screen token is rejected on sync endpoints.
                        using HttpRequestMessage pendingSyncReq = new(HttpMethod.Post, "/api/v1/highscores/sync/batch")
                        {
                                Content = JsonContent.Create(Array.Empty<HighscoreDto>())
                        };
                        pendingSyncReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        using HttpResponseMessage pendingSyncResp = await client.SendAsync(pendingSyncReq, TestContext.Current.CancellationToken);
                        Assert.Equal(HttpStatusCode.Unauthorized, pendingSyncResp.StatusCode);

                        // 2. Basic AuthService user can view statistics.
                        string basicUserJwt = CreateAuthServiceJwt(role: "Viewer", permissions: []);
                        using HttpRequestMessage userStatsReq = new(HttpMethod.Get, "/api/v1/highscores/statistics");
                        userStatsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", basicUserJwt);
                        using HttpResponseMessage userStatsResp = await client.SendAsync(userStatsReq, TestContext.Current.CancellationToken);
                        Assert.Equal(HttpStatusCode.OK, userStatsResp.StatusCode);

                        // 3. Once approved in ScreenManagerService, screen can sync and read statistics, but cannot delete Hub highscores.
                        screenManager.AllowToken(token: token, screenId: screenId, nodeId: "kiosk-01");

                        using HttpRequestMessage approvedSyncReq = new(HttpMethod.Post, "/api/v1/highscores/sync/batch")
                        {
                                Content = JsonContent.Create(Array.Empty<HighscoreDto>())
                        };
                        approvedSyncReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        using HttpResponseMessage approvedSyncResp = await client.SendAsync(approvedSyncReq, TestContext.Current.CancellationToken);
                        Assert.Equal(HttpStatusCode.OK, approvedSyncResp.StatusCode);

                        using HttpRequestMessage screenStatsReq = new(HttpMethod.Get, "/api/v1/highscores/statistics");
                        screenStatsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        using HttpResponseMessage screenStatsResp = await client.SendAsync(screenStatsReq, TestContext.Current.CancellationToken);
                        Assert.Equal(HttpStatusCode.OK, screenStatsResp.StatusCode);

                        using HttpRequestMessage screenDeleteReq = new(HttpMethod.Delete, $"/api/v1/highscores/{Guid.CreateVersion7()}");
                        screenDeleteReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        using HttpResponseMessage screenDeleteResp = await client.SendAsync(screenDeleteReq, TestContext.Current.CancellationToken);
                        Assert.Equal(HttpStatusCode.Unauthorized, screenDeleteResp.StatusCode);

                        // 4. Once revoked in ScreenManagerService, next sync is rejected immediately.
                        screenManager.RevokeToken(token: token);
                        using HttpRequestMessage revokedSyncReq = new(HttpMethod.Post, "/api/v1/highscores/sync/batch")
                        {
                                Content = JsonContent.Create(Array.Empty<HighscoreDto>())
                        };
                        revokedSyncReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        using HttpResponseMessage revokedSyncResp = await client.SendAsync(revokedSyncReq, TestContext.Current.CancellationToken);
                        Assert.Equal(HttpStatusCode.Unauthorized, revokedSyncResp.StatusCode);
                }

                private WebApplicationFactory<HubApiMarker> CreateHubFactory(StubScreenManagerClient screenManagerClient)
                {
                        return new WebApplicationFactory<HubApiMarker>()
                                .WithWebHostBuilder(builder =>
                                {
                                        builder.UseSetting("ConnectionStrings:HighscoreDatabase", this._fixture.ConnectionString);
                                        builder.UseSetting("Jwt:Issuer", JWT_ISSUER);
                                        builder.UseSetting("Jwt:Audience", JWT_AUDIENCE);
                                        builder.UseSetting("Jwt:SigningKey", TEST_SIGNING_KEY_BASE64);
                                        builder.ConfigureServices(services =>
                                        {
                                                services.RemoveAll<IScreenManagerClient>();
                                                services.AddSingleton<IScreenManagerClient>(screenManagerClient);
                                        });
                                });
                }

                private static string CreateAuthServiceJwt(string role, IReadOnlyList<string> permissions)
                {
                        SymmetricSecurityKey key = new(Convert.FromBase64String(TEST_SIGNING_KEY_BASE64));
                        SigningCredentials creds = new(key, SecurityAlgorithms.HmacSha256);

                        List<Claim> claims =
                        [
                                new Claim("sub", Guid.CreateVersion7().ToString()),
                                new Claim("name", "test-user"),
                                new Claim("role", role)
                        ];

                        foreach (string permission in permissions)
                        {
                                claims.Add(new Claim("permission", permission));
                        }

                        JwtSecurityToken token = new(
                                issuer: JWT_ISSUER,
                                audience: JWT_AUDIENCE,
                                claims: claims,
                                notBefore: DateTime.UtcNow.AddMinutes(-1),
                                expires: DateTime.UtcNow.AddMinutes(10),
                                signingCredentials: creds);

                        return new JwtSecurityTokenHandler().WriteToken(token);
                }
        }
}

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using HighscoreService.Hub.Api;
using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using HighscoreService.Sdk.Models.Statistics.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace HighscoreService.Tests.Hub
{
        /// <summary>
        /// End-to-end integration tests for single-game analytics, negative scores, item throws,
        /// 3-hour rolling leaderboard filtering, and EditorService auth / warning fallback.
        /// </summary>
        [Collection(MsSqlHighscoreDatabaseCollection.COLLECTION_NAME)]
        public sealed class HubGameAnalyticsAndAuthTests(MsSqlHighscoreDatabaseFixture fixture)
        {
                private const string JWT_ISSUER = "Oekolariet.AuthService";
                private const string JWT_AUDIENCE = "Oekolariet.Platform";
                private const string TEST_INTERNAL_API_KEY = "test-editor-service-internal-key-12345";
                private static readonly string TEST_SIGNING_KEY_BASE64 =
                        Convert.ToBase64String(inArray: Encoding.UTF8.GetBytes(s: "test-highscore-jwt-signing-key-at-least-32-bytes!"));

                private readonly MsSqlHighscoreDatabaseFixture _fixture = fixture;

                /// <summary>
                /// Verifies per-game statistics end-to-end (SQL Server persistence, no PII in JSON,
                /// rolling 3h leaderboard window without deleting historical plays, and EditorService SDK calls).
                /// </summary>
                [Fact]
                public async Task GetGameAnalyticsAsync_PersistsThrowsAndNegativeScores_AndKeepsHistoryBeyond3HoursAsync()
                {
                        await this._fixture.ResetDatabaseAsync();
                        CancellationToken ct = TestContext.Current.CancellationToken;
                        using WebApplicationFactory<HubApiMarker> factory = this.CreateHubFactory(allowUnauthenticatedFallback: true);

                        using HttpClient adminHttpClient = factory.CreateClient();
                        adminHttpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                                scheme: "Bearer",
                                parameter: CreateAuthServiceJwt(role: "Administrator", permissions: ["DeleteGame"]));
                        HighscoreServiceClient adminSdk = new(httpClient: adminHttpClient);

                        Guid gameId = Guid.CreateVersion7();
                        Guid itemPlastic = Guid.CreateVersion7();
                        DateTimeOffset now = DateTimeOffset.UtcNow;

                        // Play 1: 4 hours ago (outside 3h Top 10 leaderboard, MUST remain in SQL Server for statistics).
                        await adminSdk.RecordAsync(
                                request: new RecordHighscoreRequest(
                                        Id: null,
                                        Name: "SecretPlayerOld",
                                        Age: 10,
                                        Score: 100,
                                        SenderMacAddress: "AA:BB:CC:DD:EE:01",
                                        GameId: gameId,
                                        PlayedAtUtc: now.AddHours(hours: -4),
                                        IsTimedOut: false,
                                        ItemThrows: [new ItemThrowRequest(ItemId: itemPlastic, Correct: 10, Wrong: 0)]),
                                cancellationToken: ct);

                        // Play 2: 1 hour ago with negative score (inside 3h Top 10 leaderboard).
                        await adminSdk.RecordAsync(
                                request: new RecordHighscoreRequest(
                                        Id: null,
                                        Name: "SecretPlayerRecent",
                                        Age: 11,
                                        Score: -20,
                                        SenderMacAddress: "AA:BB:CC:DD:EE:01",
                                        GameId: gameId,
                                        PlayedAtUtc: now.AddHours(hours: -1),
                                        IsTimedOut: false,
                                        ItemThrows: [new ItemThrowRequest(ItemId: itemPlastic, Correct: 1, Wrong: 3)]),
                                cancellationToken: ct);

                        // Public Top 10 leaderboard returns only last 3 hours (still includes negative scores!).
                        PagedHighscoreResponse leaderboard = await adminSdk.QueryAsync(
                                query: new HighscoreQueryRequest(GameId: gameId, Page: 1, PageSize: 10),
                                cancellationToken: ct);

                        Assert.Equal(expected: 1, actual: leaderboard.TotalCount);
                        Assert.Equal(expected: -20, actual: leaderboard.Items[0].Score);

                        // EditorService client using X-Internal-Api-Key queries statistics across full history.
                        using HttpClient editorHttpClient = factory.CreateClient();
                        editorHttpClient.DefaultRequestHeaders.Add(name: "X-Internal-Api-Key", value: TEST_INTERNAL_API_KEY);
                        HighscoreServiceClient editorSdk = new(httpClient: editorHttpClient);

                        GameAnalyticsResponse analytics = await editorSdk.GetGameAnalyticsAsync(
                                gameId: gameId,
                                query: new GameAnalyticsQueryRequest(
                                        From: now.AddHours(hours: -6),
                                        To: now.AddMinutes(minutes: 5),
                                        MinAge: 5,
                                        MaxAge: 15,
                                        MaxScore: 100),
                                cancellationToken: ct);

                        Assert.Equal(expected: 2, actual: analytics.TotalPlays);
                        Assert.Equal(expected: 1, actual: analytics.MaxScoreCount);
                        Assert.Equal(expected: 1, actual: analytics.BelowZeroCount);
                        Assert.Equal(expected: 40.0, actual: analytics.AverageScore);
                        Assert.Single(collection: analytics.ItemStatistics);
                        Assert.Equal(expected: 11, actual: analytics.ItemStatistics[0].CorrectTotal);
                        Assert.Equal(expected: 3, actual: analytics.ItemStatistics[0].WrongTotal);

                        // Verify no player names or MAC addresses ever appear in the raw JSON response.
                        string rawJson = await editorHttpClient.GetStringAsync(
                                requestUri: $"/api/v1/highscores/games/{gameId}/statistics?maxScore=100",
                                cancellationToken: ct);
                        Assert.DoesNotContain(expectedSubstring: "SecretPlayerOld", actualString: rawJson, comparisonType: StringComparison.Ordinal);
                        Assert.DoesNotContain(expectedSubstring: "SecretPlayerRecent", actualString: rawJson, comparisonType: StringComparison.Ordinal);
                        Assert.DoesNotContain(expectedSubstring: "AA:BB:CC:DD:EE:01", actualString: rawJson, comparisonType: StringComparison.Ordinal);
                }

                /// <summary>
                /// Verifies internal service-key auth, Staff vs LimitedStaff role checks, invalid-credential 401s,
                /// and temporary unauthenticated warning fallback behavior.
                /// </summary>
                [Fact]
                public async Task EditorServiceEndpoints_EnforceCredentialsWhenProvided_AndSupportFallbackToggleAsync()
                {
                        await this._fixture.ResetDatabaseAsync();
                        CancellationToken ct = TestContext.Current.CancellationToken;
                        Guid gameId = Guid.CreateVersion7();

                        // 1. Strict mode (fallback disabled): anonymous requests return 401; valid X-Internal-Api-Key & Staff succeed.
                        using WebApplicationFactory<HubApiMarker> strictFactory = this.CreateHubFactory(allowUnauthenticatedFallback: false);
                        using HttpClient anonStrict = strictFactory.CreateClient();
                        using HttpResponseMessage strictStatsAnon = await anonStrict.GetAsync(
                                requestUri: $"/api/v1/highscores/games/{gameId}/statistics?maxScore=100",
                                cancellationToken: ct);
                        using HttpResponseMessage strictDeleteAnon = await anonStrict.DeleteAsync(
                                requestUri: $"/api/v1/highscores/games/{gameId}",
                                cancellationToken: ct);

                        Assert.Equal(expected: HttpStatusCode.Unauthorized, actual: strictStatsAnon.StatusCode);
                        Assert.Equal(expected: HttpStatusCode.Unauthorized, actual: strictDeleteAnon.StatusCode);

                        // Staff JWT may delete game highscores; LimitedStaff is forbidden (403) on delete.
                        using HttpClient limitedStaffClient = strictFactory.CreateClient();
                        limitedStaffClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                                scheme: "Bearer",
                                parameter: CreateAuthServiceJwt(role: "LimitedStaff", permissions: []));
                        using HttpResponseMessage limitedDelete = await limitedStaffClient.DeleteAsync(
                                requestUri: $"/api/v1/highscores/games/{gameId}",
                                cancellationToken: ct);
                        Assert.Equal(expected: HttpStatusCode.Forbidden, actual: limitedDelete.StatusCode);

                        using HttpClient staffClient = strictFactory.CreateClient();
                        staffClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                                scheme: "Bearer",
                                parameter: CreateAuthServiceJwt(role: "Staff", permissions: []));
                        using HttpResponseMessage staffDelete = await staffClient.DeleteAsync(
                                requestUri: $"/api/v1/highscores/games/{gameId}",
                                cancellationToken: ct);
                        Assert.Equal(expected: HttpStatusCode.OK, actual: staffDelete.StatusCode);

                        // 2. Fallback mode (temporary bypass enabled): anonymous succeeds with warning, bad key STILL returns 401.
                        using WebApplicationFactory<HubApiMarker> fallbackFactory = this.CreateHubFactory(allowUnauthenticatedFallback: true);
                        using HttpClient anonFallback = fallbackFactory.CreateClient();
                        using HttpResponseMessage fallbackStats = await anonFallback.GetAsync(
                                requestUri: $"/api/v1/highscores/games/{gameId}/statistics?maxScore=100",
                                cancellationToken: ct);
                        Assert.Equal(expected: HttpStatusCode.OK, actual: fallbackStats.StatusCode);

                        using HttpClient badKeyClient = fallbackFactory.CreateClient();
                        badKeyClient.DefaultRequestHeaders.Add(name: "X-Internal-Api-Key", value: "wrong-key");
                        using HttpResponseMessage badKeyDelete = await badKeyClient.DeleteAsync(
                                requestUri: $"/api/v1/highscores/games/{gameId}",
                                cancellationToken: ct);
                        Assert.Equal(expected: HttpStatusCode.Unauthorized, actual: badKeyDelete.StatusCode);
                }

                /// <summary>
                /// Verifies customizable <c>RollingWindowHours</c>, newest-on-top ties, exact at-time ranking
                /// bounds (<c>PlayedAtUtc &lt;= entry</c>), and <c>OutsideTop10Count</c>/<c>OutsideTop10Percent</c>.
                /// </summary>
                [Fact]
                public async Task RecordAsync_RespectsCustomRollingWindow_NewestTieWins_AndTracksOutsideTop10Async()
                {
                        await this._fixture.ResetDatabaseAsync();
                        CancellationToken ct = TestContext.Current.CancellationToken;
                        using WebApplicationFactory<HubApiMarker> factory = this.CreateHubFactory(allowUnauthenticatedFallback: true);

                        using HttpClient httpClient = factory.CreateClient();
                        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                                scheme: "Bearer",
                                parameter: CreateAuthServiceJwt(role: "Administrator", permissions: ["DeleteGame"]));
                        HighscoreServiceClient sdk = new(httpClient: httpClient);

                        Guid gameId = Guid.CreateVersion7();
                        DateTimeOffset now = DateTimeOffset.UtcNow;

                        // 1. Seed 11 players in descending score order (110..100) so sequential ranks 1..11 are recorded.
                        for (int offset = 0; offset < 11; offset++)
                        {
                                await sdk.RecordAsync(
                                        request: new RecordHighscoreRequest(
                                                Id: null,
                                                Name: $"Seed{offset}",
                                                Age: 10,
                                                Score: 110 - offset,
                                                SenderMacAddress: "AA:BB:CC:DD:EE:01",
                                                GameId: gameId,
                                                PlayedAtUtc: now.AddHours(hours: -2).AddMinutes(minutes: offset),
                                                RollingWindowHours: 24),
                                        cancellationToken: ct);
                        }

                        // 2. New play at -10m with score 50 and RollingWindowHours = 1 ignores -2h scores -> Rank 1!
                        HighscoreResponse oneHourRank = await sdk.RecordAsync(
                                request: new RecordHighscoreRequest(
                                        Id: null,
                                        Name: "OneHourWindow",
                                        Age: 10,
                                        Score: 50,
                                        SenderMacAddress: "AA:BB:CC:DD:EE:01",
                                        GameId: gameId,
                                        PlayedAtUtc: now.AddMinutes(minutes: -10),
                                        RollingWindowHours: 1),
                                cancellationToken: ct);
                        Assert.Equal(expected: 1, actual: oneHourRank.RankingAtTimeOfScoring);

                        // 3. New play at -5m tying top score (110) with RollingWindowHours = 24 -> newest tie gets Rank 1!
                        HighscoreResponse tiedFirst = await sdk.RecordAsync(
                                request: new RecordHighscoreRequest(
                                        Id: null,
                                        Name: "NewTieFirst",
                                        Age: 10,
                                        Score: 110,
                                        SenderMacAddress: "AA:BB:CC:DD:EE:01",
                                        GameId: gameId,
                                        PlayedAtUtc: now.AddMinutes(minutes: -5),
                                        RollingWindowHours: 24),
                                cancellationToken: ct);
                        Assert.Equal(expected: 1, actual: tiedFirst.RankingAtTimeOfScoring);

                        // 4. Backdated play at -3h with score 10 is evaluated BEFORE -2h plays -> Rank 1 at that time!
                        HighscoreResponse historicalFirst = await sdk.RecordAsync(
                                request: new RecordHighscoreRequest(
                                        Id: null,
                                        Name: "EarlyBird",
                                        Age: 10,
                                        Score: 10,
                                        SenderMacAddress: "AA:BB:CC:DD:EE:01",
                                        GameId: gameId,
                                        PlayedAtUtc: now.AddHours(hours: -3),
                                        RollingWindowHours: 24),
                                cancellationToken: ct);
                        Assert.Equal(expected: 1, actual: historicalFirst.RankingAtTimeOfScoring);

                        // 5. Low score at now with RollingWindowHours = 24 misses Top 10 (Rank 13 -> OutsideTop10).
                        HighscoreResponse missedBoard = await sdk.RecordAsync(
                                request: new RecordHighscoreRequest(
                                        Id: null,
                                        Name: "MissedBoard",
                                        Age: 10,
                                        Score: 5,
                                        SenderMacAddress: "AA:BB:CC:DD:EE:01",
                                        GameId: gameId,
                                        PlayedAtUtc: now,
                                        RollingWindowHours: 24),
                                cancellationToken: ct);
                        Assert.True(condition: missedBoard.RankingAtTimeOfScoring > 10);

                        TopRankSummaryResponse top5 = await sdk.GetTopRankSummaryAsync(
                                gameId: gameId,
                                topN: 5,
                                cancellationToken: ct);
                        TopRankSummaryResponse top10 = await sdk.GetTopRankSummaryAsync(
                                gameId: gameId,
                                topN: 10,
                                cancellationToken: ct);

                        Assert.Equal(expected: 15, actual: top5.TotalPlays);
                        Assert.Equal(expected: 5, actual: top5.TopN);
                        Assert.Equal(expected: 7, actual: top5.OutsideTopNCount);
                        Assert.Equal(expected: 2, actual: top10.OutsideTopNCount);
                        Assert.True(condition: top5.OutsideTopNCount > top10.OutsideTopNCount);
                        Assert.Equal(expected: top5.TotalPlays, actual: top5.WithinTopNCount + top5.OutsideTopNCount);
                        Assert.True(condition: top10.OutsideTopNPercent > 0.0);
                        Assert.True(condition: top10.FirstPlaceCount >= 3);
                }

                private WebApplicationFactory<HubApiMarker> CreateHubFactory(bool allowUnauthenticatedFallback)
                {
                        return new WebApplicationFactory<HubApiMarker>()
                                .WithWebHostBuilder(builder =>
                                {
                                        builder.UseSetting(key: "ConnectionStrings:HighscoreDatabase", value: this._fixture.ConnectionString);
                                        builder.UseSetting(key: "Jwt:Issuer", value: JWT_ISSUER);
                                        builder.UseSetting(key: "Jwt:Audience", value: JWT_AUDIENCE);
                                        builder.UseSetting(key: "Jwt:SigningKey", value: TEST_SIGNING_KEY_BASE64);
                                        builder.UseSetting(key: "InternalServiceAuth:EditorServiceApiKey", value: TEST_INTERNAL_API_KEY);
                                        builder.UseSetting(
                                                key: "InternalServiceAuth:AllowUnauthenticatedEditorFallback",
                                                value: allowUnauthenticatedFallback.ToString());
                                });
                }

                private static string CreateAuthServiceJwt(string role, IReadOnlyList<string> permissions)
                {
                        SymmetricSecurityKey key = new(key: Convert.FromBase64String(s: TEST_SIGNING_KEY_BASE64));
                        SigningCredentials creds = new(key: key, algorithm: SecurityAlgorithms.HmacSha256);

                        List<Claim> claims =
                        [
                                new Claim(type: "sub", value: Guid.CreateVersion7().ToString()),
                                new Claim(type: "name", value: "test-user"),
                                new Claim(type: "role", value: role)
                        ];

                        foreach (string permission in permissions)
                        {
                                claims.Add(item: new Claim(type: "permission", value: permission));
                        }

                        JwtSecurityToken token = new(
                                issuer: JWT_ISSUER,
                                audience: JWT_AUDIENCE,
                                claims: claims,
                                notBefore: DateTime.UtcNow.AddMinutes(value: -1),
                                expires: DateTime.UtcNow.AddMinutes(value: 10),
                                signingCredentials: creds);

                        return new JwtSecurityTokenHandler().WriteToken(token: token);
                }
        }
}


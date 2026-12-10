namespace ScreenServer.Tests.Highscore;

using System.Text.Json;
using HighscoreService.Sdk.Client;
using ScreenServer.Application.CommandHandlers.Kiosk;
using ScreenServer.Application.Common;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Entities;
using ScreenServer.Infrastructure.Highscore;
using ScreenServer.Tests.TestDoubles;
using MsOptions = Microsoft.Extensions.Options.Options;

/// <summary>
/// Verifies <see cref="SubmitScoreCommandHandler"/> forwards negative scores and per-item throw lists.
/// </summary>
public sealed class SubmitScoreItemThrowsTests
{
        /// <summary>
        /// Ensures negative scores and JSON-deserialized <c>itemThrows</c> lists reach <see cref="IHighscoreServiceClient"/>.
        /// </summary>
        [Fact]
        public async Task HandleAsync_ForwardsNegativeScoreAndJsonItemThrowsAsync()
        {
                var options = MsOptions.Create(options: new ScreenServerOptions());
                CapturingHighscoreServiceClient client = new();
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);
                SubmitScoreCommandHandler handler = new(
                        highscoreClient: client,
                        leaderboardService: new LeaderboardQueryService(highscoreClient: client),
                        connectivityState: connectivityState,
                        packageStore: new StubLocalPackageStore(),
                        nameSanitizer: new PlayerNameSanitizer(options: options),
                        options: options);

                Guid itemId = Guid.CreateVersion7();
                string jsonArray = $"[{{\"ItemId\":\"{itemId}\",\"Correct\":2.0,\"Wrong\":5}}]";
                using JsonDocument doc = JsonDocument.Parse(json: jsonArray);

                Dictionary<string, object?> payload = new(comparer: StringComparer.Ordinal)
                {
                        ["playerName"] = "Mads",
                        ["playerAge"] = 12,
                        ["score"] = -30,
                        ["rollingWindowHours"] = 6,
                        ["itemThrows"] = doc.RootElement.Clone()
                };

                await handler.HandleAsync(payload: payload, cancellationToken: CancellationToken.None);

                Assert.NotNull(client.LastRecordedRequest);
                Assert.Equal(expected: -30, actual: client.LastRecordedRequest!.Score);
                Assert.Equal(expected: 6, actual: client.LastRecordedRequest.RollingWindowHours);
                Assert.NotNull(client.LastRecordedRequest.ItemThrows);
                Assert.Single(collection: client.LastRecordedRequest.ItemThrows!);
                Assert.Equal(expected: itemId, actual: client.LastRecordedRequest.ItemThrows![0].ItemId);
                Assert.Equal(expected: 2, actual: client.LastRecordedRequest.ItemThrows![0].Correct);
                Assert.Equal(expected: 5, actual: client.LastRecordedRequest.ItemThrows![0].Wrong);
        }

        /// <summary>
        /// Ensures omitted age stays <see langword="null"/>, timed-out blank names stay <see langword="null"/>,
        /// and <c>topN</c> is forwarded as <c>PageSize</c>.
        /// </summary>
        [Fact]
        public async Task HandleAsync_PreservesNullAgeAndTimedOutBlankName_AndForwardsTopNAsync()
        {
                var options = MsOptions.Create(options: new ScreenServerOptions());
                CapturingHighscoreServiceClient client = new();
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);
                SubmitScoreCommandHandler handler = new(
                        highscoreClient: client,
                        leaderboardService: new LeaderboardQueryService(highscoreClient: client),
                        connectivityState: connectivityState,
                        packageStore: new StubLocalPackageStore(),
                        nameSanitizer: new PlayerNameSanitizer(options: options),
                        options: options);

                Dictionary<string, object?> payload = new(comparer: StringComparer.Ordinal)
                {
                        ["playerName"] = "   ",
                        ["score"] = 20,
                        ["isTimedOut"] = true,
                        ["topN"] = 5
                };

                await handler.HandleAsync(payload: payload, cancellationToken: CancellationToken.None);

                Assert.NotNull(client.LastRecordedRequest);
                Assert.Null(client.LastRecordedRequest!.Age);
                Assert.Null(client.LastRecordedRequest.Name);
                Assert.NotNull(client.LastQueryRequest);
                Assert.Equal(expected: 5, actual: client.LastQueryRequest!.PageSize);
        }

        /// <summary>
        /// Ensures <see cref="SubmitScoreCommandHandler"/> falls back to the active package's <c>initialState</c>
        /// for <c>gameId</c> when omitted from the incoming payload.
        /// </summary>
        [Fact]
        public async Task HandleAsync_ResolvesGameIdFromActivePackageInitialState_WhenOmittedFromPayloadAsync()
        {
                Guid publishedGameId = Guid.CreateVersion7();
                string implementationJson = $$"""
                        {
                                "initialState": {
                                        "gameId": "{{publishedGameId}}",
                                        "rollingWindowHours": 3,
                                        "topN": 10
                                }
                        }
                        """;

                ActivePackageSnapshot snapshot = new(
                        Package: new ScreenBundlePackage(
                                TemplateId: null,
                                TemplateSchemaJson: null,
                                ImplementationJson: implementationJson,
                                Assets: [],
                                BundleChecksum: "checksum",
                                SequenceVersion: 1),
                        ResolvedImplementationJson: implementationJson,
                        ResolvedTemplateSchemaJson: null);

                var options = MsOptions.Create(options: new ScreenServerOptions());
                CapturingHighscoreServiceClient client = new();
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);
                SubmitScoreCommandHandler handler = new(
                        highscoreClient: client,
                        leaderboardService: new LeaderboardQueryService(highscoreClient: client),
                        connectivityState: connectivityState,
                        packageStore: new StubLocalPackageStore(currentPackage: snapshot),
                        nameSanitizer: new PlayerNameSanitizer(options: options),
                        options: options);

                Dictionary<string, object?> payload = new(comparer: StringComparer.Ordinal)
                {
                        ["playerName"] = "Freja",
                        ["playerAge"] = 10,
                        ["score"] = 120
                };

                await handler.HandleAsync(payload: payload, cancellationToken: CancellationToken.None);

                Assert.NotNull(client.LastRecordedRequest);
                Assert.Equal(expected: publishedGameId, actual: client.LastRecordedRequest!.GameId);
                Assert.NotNull(client.LastQueryRequest);
                Assert.Equal(expected: publishedGameId, actual: client.LastQueryRequest!.GameId);
        }
}

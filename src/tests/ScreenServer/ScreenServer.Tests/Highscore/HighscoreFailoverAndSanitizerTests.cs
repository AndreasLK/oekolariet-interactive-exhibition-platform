namespace ScreenServer.Tests.Highscore;

using System.Net;
using System.Text;
using System.Text.Json;
using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Models.Highscores.Responses;
using Microsoft.Extensions.Logging.Abstractions;
using ScreenServer.Application.CommandHandlers.Kiosk;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Facade.Dtos;
using ScreenServer.Infrastructure.Highscore;
using ScreenServer.Tests.TestDoubles;
using MsOptions = Microsoft.Extensions.Options.Options;

/// <summary>
/// Verifies player-name sanitization, Hub-to-Screen failover, live offline state tracking, and host commands.
/// </summary>
public sealed class HighscoreFailoverAndSanitizerTests
{
        /// <summary>
        /// Verifies that blocked words are masked, control chars are stripped, and empty names fall back to Guest.
        /// </summary>
        [Fact]
        public void Sanitize_MasksProfanityAndNormalizesInput()
        {
                var options = MsOptions.Create(options: new ScreenServerOptions());
                PlayerNameSanitizer sanitizer = new(options: options);

                Assert.Equal(expected: "Guest", actual: sanitizer.Sanitize(rawName: "   "));
                Assert.Equal(expected: "Alex ****", actual: sanitizer.Sanitize(rawName: "  Alex\tshit  "));
                Assert.Equal(expected: 24, actual: sanitizer.Sanitize(rawName: new string(c: 'A', count: 40)).Length);
        }

        /// <summary>
        /// Verifies that Hub 503 triggers fallback to the local Screen Highscore Service and flips <c>IsOffline</c> to true.
        /// </summary>
        [Fact]
        public async Task ExecuteAsync_WhenHubFails_FallsBackToLocalScreenAndMarksOfflineAsync()
        {
                var options = MsOptions.Create(options: new ScreenServerOptions
                {
                        HubFailureCooldownSeconds = 30
                });
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);

                // Simulate a central Hub outage (HTTP 503) paired with a healthy local Screen Highscore fallback.
                using HubConnectivityHandler hubHandler = new(connectivityState: connectivityState)
                {
                        InnerHandler = new StubHttpHandler(responder: static _ =>
                                new HttpResponseMessage(statusCode: HttpStatusCode.ServiceUnavailable))
                };

                using HttpClient hubClient = new(handler: hubHandler)
                {
                        BaseAddress = new Uri(uriString: "http://hub.local/")
                };

                using HttpClient localScreenClient = new(handler: new StubHttpHandler(responder: this.RespondFromLocalScreen))
                {
                        BaseAddress = new Uri(uriString: "http://screen.local/")
                };

                IHighscoreServiceClient sdkClient = new HighscoreServiceClient(
                        primaryHttpClient: hubClient,
                        fallbackHttpClient: localScreenClient,
                        hubTimeoutSeconds: 3);

                LeaderboardQueryService leaderboardService = new(highscoreClient: sdkClient);
                StubLocalPackageStore packageStore = new();
                IKioskCommandHandler[] handlers =
                [
                        new SubmitScoreCommandHandler(
                                highscoreClient: sdkClient,
                                leaderboardService: leaderboardService,
                                connectivityState: connectivityState,
                                packageStore: packageStore,
                                nameSanitizer: new PlayerNameSanitizer(options: options),
                                options: options),
                        new FetchLeaderboardCommandHandler(
                                leaderboardService: leaderboardService,
                                connectivityState: connectivityState,
                                packageStore: packageStore,
                                options: options),
                        new FetchStatsCommandHandler(
                                highscoreClient: sdkClient,
                                connectivityState: connectivityState,
                                packageStore: packageStore,
                                options: options,
                                logger: NullLogger<FetchStatsCommandHandler>.Instance)
                ];

                KioskCommandRouter router = new(handlers: handlers, connectivityState: connectivityState);

                HostCommandResponse response = await router.ExecuteAsync(
                        request: new HostCommandRequest(
                                Command: "SubmitScore",
                                Payload: new Dictionary<string, object?>
                                {
                                        ["playerName"] = "shitPlayer",
                                        ["playerAge"] = 14,
                                        ["score"] = 250
                                }),
                        cancellationToken: CancellationToken.None);

                Assert.True(condition: response.Succeeded);
                Assert.True(condition: response.IsOffline);
                Assert.True(condition: connectivityState.IsOffline);
                Assert.True(condition: response.DataSources.ContainsKey(key: "leaderboard"));
                Assert.Equal(expected: true, actual: response.StateUpdates["isOffline"]);
        }

        /// <summary>
        /// Simulates the local co-located Highscore Screen API handling score creation and leaderboard reads during Hub outage.
        /// </summary>
        /// <param name="request">Outgoing HTTP request from <see cref="HighscoreServiceClient"/>.</param>
        /// <returns>Stub JSON response matching Highscore Service contracts.</returns>
        private HttpResponseMessage RespondFromLocalScreen(HttpRequestMessage request)
        {
                string path = request.RequestUri?.AbsolutePath ?? string.Empty;

                if (request.Method == HttpMethod.Post && path.EndsWith(value: "/api/v1/highscores", comparisonType: StringComparison.Ordinal))
                {
                        HighscoreResponse created = new(
                                Id: Guid.CreateVersion7(),
                                Name: "Guest",
                                Age: 14,
                                Score: 250,
                                SenderMacAddress: "02:42:AC:11:00:10",
                                GameId: Guid.Parse(input: "11111111-1111-1111-1111-111111111111"),
                                PlayedAtUtc: DateTimeOffset.UtcNow,
                                RankingAtTimeOfScoring: 1,
                                IsTimedOut: false);

                        return this.JsonResponse(statusCode: HttpStatusCode.Created, payload: created);
                }

                PagedHighscoreResponse page = new(
                        Items: [],
                        TotalCount: 0,
                        Page: 1,
                        PageSize: 10);

                return this.JsonResponse(statusCode: HttpStatusCode.OK, payload: page);
        }

        /// <summary>
        /// Serializes <paramref name="payload"/> into a JSON <see cref="HttpResponseMessage"/> with the given status code.
        /// </summary>
        /// <typeparam name="T">Response payload type.</typeparam>
        /// <param name="statusCode">HTTP status code to return.</param>
        /// <param name="payload">Response DTO.</param>
        /// <returns>Constructed HTTP response.</returns>
        private HttpResponseMessage JsonResponse<T>(HttpStatusCode statusCode, T payload)
        {
                string json = JsonSerializer.Serialize(value: payload);
                return new HttpResponseMessage(statusCode: statusCode)
                {
                        Content = new StringContent(content: json, encoding: Encoding.UTF8, mediaType: "application/json")
                };
        }

        /// <summary>
        /// Minimal <see cref="HttpMessageHandler"/> delegate wrapper for deterministic HTTP unit tests without network calls.
        /// </summary>
        /// <param name="responder">Callback producing the response for each outgoing request.</param>
        private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
        {
                /// <inheritdoc />
                protected override Task<HttpResponseMessage> SendAsync(
                        HttpRequestMessage request,
                        CancellationToken cancellationToken)
                {
                        return Task.FromResult(result: responder(arg: request));
                }
        }
}


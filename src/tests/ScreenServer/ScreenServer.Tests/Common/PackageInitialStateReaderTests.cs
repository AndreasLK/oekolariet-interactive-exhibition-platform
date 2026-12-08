namespace ScreenServer.Tests.Common;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ScreenServer.Application.CommandHandlers.Kiosk;
using ScreenServer.Application.Common;
using ScreenServer.Application.Options;
using ScreenServer.Domain.Entities;
using ScreenServer.Facade.Dtos;
using ScreenServer.Infrastructure.Highscore;
using ScreenServer.Tests.TestDoubles;

/// <summary>
/// Unit tests verifying <see cref="PackageInitialStateReader"/> and startup fallback behavior
/// in <see cref="FetchLeaderboardCommandHandler"/> and <see cref="FetchStatsCommandHandler"/>.
/// </summary>
public sealed class PackageInitialStateReaderTests
{
        private const int EXPECTED_WINDOW_HOURS = 3;
        private const int EXPECTED_TOP_N = 10;
        private const int EXPLICIT_WINDOW_HOURS = 24;
        private const long PACKAGE_SEQUENCE_VERSION = 1;

        /// <summary>
        /// Verifies that camelCase and PascalCase <c>initialState</c> objects materialize primitive values
        /// while ignoring nested JSON objects and arrays.
        /// </summary>
        [Fact]
        public void ExtractInitialStatePrimitivesSupportsBothCasingConventionsAndSkipsNestedValues()
        {
                Guid expectedGameId = Guid.NewGuid();
                string json = $$"""
                        {
                                "InitialState": {
                                        "gameId": "{{expectedGameId}}",
                                        "rollingWindowHours": {{EXPECTED_WINDOW_HOURS}},
                                        "topN": {{EXPECTED_TOP_N}},
                                        "isDemo": true,
                                        "nested": { "ignored": 1 },
                                        "items": [1, 2, 3]
                                }
                        }
                        """;

                Dictionary<string, object?> result = PackageInitialStateReader.ExtractInitialStatePrimitives(implementationJson: json);

                // Primitive fields must be extracted cleanly as CLR values, while nested objects/arrays are skipped.
                Assert.Equal(expected: expectedGameId.ToString(), actual: result["gameId"]);
                Assert.Equal(expected: (long)EXPECTED_WINDOW_HOURS, actual: result["rollingWindowHours"]);
                Assert.Equal(expected: (long)EXPECTED_TOP_N, actual: result["topN"]);
                Assert.Equal(expected: true, actual: result["isDemo"]);
                Assert.False(condition: result.ContainsKey(key: "nested"));
                Assert.False(condition: result.ContainsKey(key: "items"));
        }

        /// <summary>
        /// Verifies that malformed or empty JSON never throws and safely yields an empty dictionary.
        /// </summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("{ not valid json")]
        [InlineData("[]")]
        public void ExtractInitialStatePrimitivesReturnsEmptyDictionaryForInvalidOrMissingJson(string? json)
        {
                Dictionary<string, object?> result = PackageInitialStateReader.ExtractInitialStatePrimitives(implementationJson: json);

                Assert.Empty(collection: result);
        }

        /// <summary>
        /// Verifies that explicit payload values override package defaults while missing or null payload entries
        /// fall back to the active package's <c>initialState</c>.
        /// </summary>
        [Fact]
        public void MergeWithPackageDefaultsPreservesExplicitOverridesAndFillsMissingKeys()
        {
                Guid packageGameId = Guid.NewGuid();
                string json = $$"""
                        {
                                "initialState": {
                                        "gameId": "{{packageGameId}}",
                                        "rollingWindowHours": {{EXPECTED_WINDOW_HOURS}},
                                        "topN": {{EXPECTED_TOP_N}}
                                }
                        }
                        """;

                Dictionary<string, object?> payload = new(comparer: StringComparer.Ordinal)
                {
                        ["gameId"] = null,
                        ["rollingWindowHours"] = EXPLICIT_WINDOW_HOURS
                };

                IReadOnlyDictionary<string, object?> merged = PackageInitialStateReader.MergeWithPackageDefaults(
                        payload: payload,
                        implementationJson: json);

                // Explicit null must not wipe out the package's gameId, while explicit rollingWindowHours wins.
                Assert.Equal(expected: packageGameId.ToString(), actual: merged["gameId"]);
                Assert.Equal(expected: EXPLICIT_WINDOW_HOURS, actual: merged["rollingWindowHours"]);
                Assert.Equal(expected: (long)EXPECTED_TOP_N, actual: merged["topN"]);
        }

        /// <summary>
        /// Verifies that <see cref="FetchLeaderboardCommandHandler"/> resolves <c>gameId</c>,
        /// <c>rollingWindowHours</c>, and <c>topN</c> from the active package when invoked with an empty startup payload.
        /// </summary>
        [Fact]
        public async Task FetchLeaderboardUsesActivePackageInitialStateOnEmptyStartupPayload()
        {
                Guid publishedGameId = Guid.NewGuid();
                CapturingHighscoreServiceClient highscoreClient = new();
                IOptions<ScreenServerOptions> options = Options.Create(options: new ScreenServerOptions());
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);
                StubLocalPackageStore packageStore = CreatePackageStoreWithInitialState(gameId: publishedGameId);

                FetchLeaderboardCommandHandler handler = new(
                        leaderboardService: new LeaderboardQueryService(highscoreClient: highscoreClient),
                        connectivityState: connectivityState,
                        packageStore: packageStore,
                        options: options);

                HostCommandResponse response = await handler.HandleAsync(
                        payload: new Dictionary<string, object?>(),
                        cancellationToken: CancellationToken.None);

                Assert.True(condition: response.Succeeded);
                Assert.NotNull(@object: highscoreClient.LastQueryRequest);
                Assert.Equal(expected: publishedGameId, actual: highscoreClient.LastQueryRequest.GameId);
                Assert.Equal(expected: EXPECTED_WINDOW_HOURS, actual: highscoreClient.LastQueryRequest.LastHours);
                Assert.Equal(expected: EXPECTED_TOP_N, actual: highscoreClient.LastQueryRequest.PageSize);
        }

        /// <summary>
        /// Verifies that <see cref="FetchStatsCommandHandler"/> resolves <c>gameId</c> from the active package
        /// when invoked with an empty startup payload.
        /// </summary>
        [Fact]
        public async Task FetchStatsUsesActivePackageInitialStateOnEmptyStartupPayload()
        {
                Guid publishedGameId = Guid.NewGuid();
                CapturingHighscoreServiceClient highscoreClient = new();
                IOptions<ScreenServerOptions> options = Options.Create(options: new ScreenServerOptions());
                HubConnectivityState connectivityState = new(options: options, timeProvider: TimeProvider.System);
                StubLocalPackageStore packageStore = CreatePackageStoreWithInitialState(gameId: publishedGameId);

                FetchStatsCommandHandler handler = new(
                        highscoreClient: highscoreClient,
                        connectivityState: connectivityState,
                        packageStore: packageStore,
                        options: options,
                        logger: NullLogger<FetchStatsCommandHandler>.Instance);

                HostCommandResponse response = await handler.HandleAsync(
                        payload: new Dictionary<string, object?>(),
                        cancellationToken: CancellationToken.None);

                Assert.True(condition: response.Succeeded);
                Assert.Equal(expected: publishedGameId, actual: highscoreClient.LastAnalyticsGameId);
        }

        /// <summary>
        /// Creates a <see cref="StubLocalPackageStore"/> containing a minimal package whose <c>initialState</c>
        /// matches the keys emitted by <c>EditorService</c>'s <c>GameFrameBuilder</c>.
        /// </summary>
        /// <param name="gameId">The published game identifier to embed in <c>initialState</c>.</param>
        /// <returns>A configured <see cref="StubLocalPackageStore"/> instance.</returns>
        private static StubLocalPackageStore CreatePackageStoreWithInitialState(Guid gameId)
        {
                string implementationJson = $$"""
                        {
                                "initialState": {
                                        "gameId": "{{gameId}}",
                                        "rollingWindowHours": {{EXPECTED_WINDOW_HOURS}},
                                        "topN": {{EXPECTED_TOP_N}}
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
                                SequenceVersion: PACKAGE_SEQUENCE_VERSION),
                        ResolvedImplementationJson: implementationJson,
                        ResolvedTemplateSchemaJson: null);

                return new StubLocalPackageStore(currentPackage: snapshot);
        }
}

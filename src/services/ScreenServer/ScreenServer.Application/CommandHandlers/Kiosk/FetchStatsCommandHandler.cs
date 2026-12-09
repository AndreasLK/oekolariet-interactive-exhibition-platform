namespace ScreenServer.Application.CommandHandlers.Kiosk;

using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Exceptions;
using HighscoreService.Sdk.Models.Statistics.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Options;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>FetchStats</c> kiosk host command by querying single-game analytics on the central Hub
/// and degrading gracefully when the Hub is offline or unauthorized.
/// </summary>
/// <remarks>
/// WHY: When a startup request sends an empty payload, missing keys such as <c>gameId</c> are resolved
/// from the active package's <c>initialState</c> so the kiosk immediately displays <c>bestAgeGroup</c>
/// for the published game rather than waiting for the idle timer.
/// </remarks>
public sealed class FetchStatsCommandHandler : IKioskCommandHandler
{
        private const string COMMAND_NAME = "FetchStats";
        private const string STATE_IS_OFFLINE = "isOffline";
        private const string STATE_STATS_AVAILABLE = "statsAvailable";
        private const string STATE_BEST_AGE_GROUP = "bestAgeGroup";
        private const string STATE_AVERAGE_SCORE = "averageScore";
        private const string STATE_TOTAL_PLAYS = "totalPlays";
        private const int SCORE_ROUNDING_DIGITS = 1;

        private readonly IHighscoreServiceClient _highscoreClient;
        private readonly IHubConnectivityState _connectivityState;
        private readonly ILocalPackageStore _packageStore;
        private readonly IOptions<ScreenServerOptions> _options;
        private readonly ILogger<FetchStatsCommandHandler> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="FetchStatsCommandHandler"/>.
        /// </summary>
        /// <param name="highscoreClient">Highscore Service SDK client.</param>
        /// <param name="connectivityState">Live Hub connectivity state.</param>
        /// <param name="packageStore">Local package store used to resolve active package <c>initialState</c> defaults.</param>
        /// <param name="options">Screen Server configuration options.</param>
        /// <param name="logger">Structured logger.</param>
        public FetchStatsCommandHandler(
                IHighscoreServiceClient highscoreClient,
                IHubConnectivityState connectivityState,
                ILocalPackageStore packageStore,
                IOptions<ScreenServerOptions> options,
                ILogger<FetchStatsCommandHandler> logger)
        {
                ArgumentNullException.ThrowIfNull(argument: highscoreClient);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);
                ArgumentNullException.ThrowIfNull(argument: packageStore);
                ArgumentNullException.ThrowIfNull(argument: options);
                ArgumentNullException.ThrowIfNull(argument: logger);

                this._highscoreClient = highscoreClient;
                this._connectivityState = connectivityState;
                this._packageStore = packageStore;
                this._options = options;
                this._logger = logger;
        }

        /// <inheritdoc />
        public string CommandName => COMMAND_NAME;

        /// <inheritdoc />
        public async Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken)
        {
                // Merge active package initialState defaults so startup FetchStats resolves the real gameId.
                IReadOnlyDictionary<string, object?> effectivePayload = PackageInitialStateReader.MergeWithPackageDefaults(
                        payload: payload,
                        implementationJson: this._packageStore.CurrentPackage?.ResolvedImplementationJson);

                // Query all-time single-game analytics (no rolling window) so bestAgeGroup reflects all plays ever.
                Guid gameId = CommandPayloadReader.ResolveGameId(payload: effectivePayload, defaultGameId: this._options.Value.DefaultGameId);
                Dictionary<string, object?> stateUpdates = new(comparer: StringComparer.Ordinal);

                try
                {
                        GameAnalyticsResponse analytics = await this._highscoreClient.GetGameAnalyticsAsync(
                                gameId: gameId,
                                query: new GameAnalyticsQueryRequest(),
                                cancellationToken: cancellationToken);

                        string bestAgeGroup = BestAgeGroupSelector.SelectBestBracketLabel(ageGroups: analytics.AgeGroups);
                        stateUpdates[STATE_STATS_AVAILABLE] = true;
                        stateUpdates[STATE_BEST_AGE_GROUP] = bestAgeGroup;
                        stateUpdates[STATE_AVERAGE_SCORE] = Math.Round(value: analytics.AverageScore, digits: SCORE_ROUNDING_DIGITS);
                        stateUpdates[STATE_TOTAL_PLAYS] = analytics.TotalPlays;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                        // Propagate caller-initiated cancellations rather than masking them as offline Hub fallbacks.
                        throw;
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or HighscoreServiceApiException)
                {
                        // Game analytics are Hub-only; degrade gracefully so the kiosk hides the bestAgeGroup line offline.
                        this._logger.LogDebug(
                                exception: ex,
                                message: "Game analytics unavailable from Hub; returning graceful offline fallback.");
                        stateUpdates[STATE_STATS_AVAILABLE] = false;
                        stateUpdates[STATE_BEST_AGE_GROUP] = string.Empty;
                }

                // Sample connectivity after the Hub call so mid-request outages are reflected accurately in UI state.
                bool isOffline = this._connectivityState.IsOffline;
                stateUpdates[STATE_IS_OFFLINE] = isOffline;

                // Always return Succeeded=true so the Kiosk UI renders cleanly instead of treating offline stats as a crash.
                return new HostCommandResponse(
                        Succeeded: true,
                        IsOffline: isOffline,
                        StateUpdates: stateUpdates,
                        DataSources: new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>>());
        }
}


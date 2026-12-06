namespace ScreenServer.Application.CommandHandlers.Kiosk;

using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Exceptions;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Options;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>FetchStats</c> kiosk host command, degrading gracefully when Hub statistics are offline or unauthorized.
/// </summary>
public sealed class FetchStatsCommandHandler : IKioskCommandHandler
{
        private readonly IHighscoreServiceClient _highscoreClient;
        private readonly IHubConnectivityState _connectivityState;
        private readonly IOptions<ScreenServerOptions> _options;
        private readonly ILogger<FetchStatsCommandHandler> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="FetchStatsCommandHandler"/>.
        /// </summary>
        /// <param name="highscoreClient">Highscore Service SDK client.</param>
        /// <param name="connectivityState">Live Hub connectivity state.</param>
        /// <param name="options">Screen Server configuration options.</param>
        /// <param name="logger">Structured logger.</param>
        public FetchStatsCommandHandler(
                IHighscoreServiceClient highscoreClient,
                IHubConnectivityState connectivityState,
                IOptions<ScreenServerOptions> options,
                ILogger<FetchStatsCommandHandler> logger)
        {
                ArgumentNullException.ThrowIfNull(argument: highscoreClient);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);
                ArgumentNullException.ThrowIfNull(argument: options);
                ArgumentNullException.ThrowIfNull(argument: logger);

                this._highscoreClient = highscoreClient;
                this._connectivityState = connectivityState;
                this._options = options;
                this._logger = logger;
        }

        /// <inheritdoc />
        public string CommandName => "FetchStats";

        /// <inheritdoc />
        public async Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken)
        {
                // Query central statistics; if the Hub is unreachable or rejects anonymous access, fall back below without failing the UI command.
                Guid gameId = CommandPayloadReader.ResolveGameId(payload: payload, defaultGameId: this._options.Value.DefaultGameId);
                Dictionary<string, object?> stateUpdates = new(comparer: StringComparer.Ordinal)
                {
                        ["isOffline"] = this._connectivityState.IsOffline
                };

                try
                {
                        HighscoreStatisticsResponse stats = await this._highscoreClient.GetStatisticsAsync(
                                query: new HighscoreQueryRequest(GameId: gameId),
                                cancellationToken: cancellationToken);

                        // Round percentages and averages for clean exhibition display inside JsonUiRenderer text bindings.
                        stateUpdates["statsAvailable"] = true;
                        stateUpdates["completionRatePercent"] = Math.Round(value: stats.CompletionRatePercent, digits: 1);
                        stateUpdates["averageScore"] = Math.Round(value: stats.AverageScore, digits: 1);
                        stateUpdates["totalPlays"] = stats.TotalPlays;
                        stateUpdates["statsSummary"] =
                                $"{Math.Round(value: stats.CompletionRatePercent, digits: 1)}% of guests completed (avg {Math.Round(value: stats.AverageScore, digits: 0)} pts)";
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or HighscoreServiceApiException)
                {
                        // Hub statistics are Hub-only and require user JWT; degrade gracefully when offline or unauthorized.
                        this._logger.LogDebug(
                                exception: ex,
                                message: "Historical statistics unavailable from Hub; returning graceful offline fallback.");
                        stateUpdates["statsAvailable"] = false;
                        stateUpdates["statsSummary"] = "Comparison stats unavailable offline";
                }

                // Always return Succeeded=true so the Kiosk UI renders the fallback summary rather than treating offline stats as a crash.
                return new HostCommandResponse(
                        Succeeded: true,
                        IsOffline: this._connectivityState.IsOffline,
                        StateUpdates: stateUpdates,
                        DataSources: new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>>());
        }
}


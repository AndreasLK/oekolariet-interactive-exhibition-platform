namespace ScreenServer.Application.CommandHandlers.Kiosk;

using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using Microsoft.Extensions.Options;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>SubmitScore</c> kiosk host command: sanitizes player name, records score with failover, and refreshes the leaderboard.
/// </summary>
public sealed class SubmitScoreCommandHandler : IKioskCommandHandler
{
        private readonly IHighscoreServiceClient _highscoreClient;
        private readonly ILeaderboardQueryService _leaderboardService;
        private readonly IHubConnectivityState _connectivityState;
        private readonly PlayerNameSanitizer _nameSanitizer;
        private readonly IOptions<ScreenServerOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="SubmitScoreCommandHandler"/>.
        /// </summary>
        /// <param name="highscoreClient">Resilient Highscore Service SDK client.</param>
        /// <param name="leaderboardService">Leaderboard query service.</param>
        /// <param name="connectivityState">Live Hub connectivity state.</param>
        /// <param name="nameSanitizer">Host-boundary player-name sanitizer.</param>
        /// <param name="options">Screen Server configuration options.</param>
        public SubmitScoreCommandHandler(
                IHighscoreServiceClient highscoreClient,
                ILeaderboardQueryService leaderboardService,
                IHubConnectivityState connectivityState,
                PlayerNameSanitizer nameSanitizer,
                IOptions<ScreenServerOptions> options)
        {
                ArgumentNullException.ThrowIfNull(argument: highscoreClient);
                ArgumentNullException.ThrowIfNull(argument: leaderboardService);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);
                ArgumentNullException.ThrowIfNull(argument: nameSanitizer);
                ArgumentNullException.ThrowIfNull(argument: options);

                this._highscoreClient = highscoreClient;
                this._leaderboardService = leaderboardService;
                this._connectivityState = connectivityState;
                this._nameSanitizer = nameSanitizer;
                this._options = options;
        }

        /// <inheritdoc />
        public string CommandName => "SubmitScore";

        /// <inheritdoc />
        public async Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken)
        {
                // Clamp age and score on the host boundary and mask profanity before calling Highscore Service.
                Guid gameId = CommandPayloadReader.ResolveGameId(payload: payload, defaultGameId: this._options.Value.DefaultGameId);
                string sanitizedName = this._nameSanitizer.Sanitize(rawName: CommandPayloadReader.ReadString(payload: payload, key: "playerName"));
                int age = Math.Clamp(value: CommandPayloadReader.ReadInt(payload: payload, key: "playerAge", fallback: 10), min: 1, max: 120);
                int score = Math.Max(val1: 0, val2: CommandPayloadReader.ReadInt(payload: payload, key: "score", fallback: 0));
                bool isTimedOut = CommandPayloadReader.ReadBool(payload: payload, key: "isTimedOut", fallback: false);

                RecordHighscoreRequest recordRequest = new(
                        Id: null,
                        Name: sanitizedName,
                        Age: age,
                        Score: score,
                        SenderMacAddress: this._options.Value.MacAddress,
                        GameId: gameId,
                        PlayedAtUtc: null,
                        IsTimedOut: isTimedOut);

                // HighscoreServiceClient routes Hub-first via Reverse Proxy and falls back to local Screen SQLite on outage.
                HighscoreResponse recorded = await this._highscoreClient.RecordAsync(
                        request: recordRequest,
                        cancellationToken: cancellationToken);

                // Refresh leaderboard immediately so DataSources reflects the guest's newly recorded score.
                IReadOnlyList<IReadOnlyDictionary<string, object>> leaderboard = await this._leaderboardService.LoadLeaderboardAsync(
                        gameId: gameId,
                        cancellationToken: cancellationToken);

                // Report whether the score went to the central Hub or fell back to the co-located local SQLite node.
                Dictionary<string, object?> stateUpdates = new(comparer: StringComparer.Ordinal)
                {
                        ["sanitizedPlayerName"] = recorded.Name ?? sanitizedName,
                        ["playerRank"] = recorded.RankingAtTimeOfScoring,
                        ["lastSubmitStatus"] = this._connectivityState.IsOffline ? "Saved locally (Offline)" : "Saved to Hub",
                        ["isOffline"] = this._connectivityState.IsOffline
                };

                Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>> dataSources = new(comparer: StringComparer.Ordinal)
                {
                        ["leaderboard"] = leaderboard
                };

                return new HostCommandResponse(
                        Succeeded: true,
                        IsOffline: this._connectivityState.IsOffline,
                        StateUpdates: stateUpdates,
                        DataSources: dataSources);
        }
}


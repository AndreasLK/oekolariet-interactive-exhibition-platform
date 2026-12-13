namespace ScreenServer.Application.CommandHandlers.Kiosk;

using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Exceptions;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using Microsoft.Extensions.Options;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Interfaces.Services;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>SubmitScore</c> kiosk host command: sanitizes player name, records score with failover, and refreshes the leaderboard.
/// </summary>
/// <remarks>
/// NON-STANDARD DECISION: Acts strictly as a "dumb" proxy—forwards negative scores, <c>itemThrows</c>,
/// <c>rollingWindowHours</c>, and <c>topN</c> without computing analytics or inventing missing ages/windows.
/// WHY: <c>EditorService</c> owns per-game rules, while ScreenServer keeps kiosk play responsive during Hub outages.
/// </remarks>
public sealed class SubmitScoreCommandHandler : IKioskCommandHandler
{
        private readonly IHighscoreServiceClient _highscoreClient;
        private readonly ILeaderboardQueryService _leaderboardService;
        private readonly IHubConnectivityState _connectivityState;
        private readonly ILocalPackageStore _packageStore;
        private readonly PlayerNameSanitizer _nameSanitizer;
        private readonly IApprovedPlayerNameValidator? _approvedNameValidator;
        private readonly IOptions<ScreenServerOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="SubmitScoreCommandHandler"/>.
        /// </summary>
        /// <param name="highscoreClient">Resilient Highscore Service SDK client.</param>
        /// <param name="leaderboardService">Leaderboard query service.</param>
        /// <param name="connectivityState">Live Hub connectivity state.</param>
        /// <param name="packageStore">Local package store used to resolve active package <c>initialState</c> defaults.</param>
        /// <param name="nameSanitizer">Host-boundary player-name sanitizer.</param>
        /// <param name="options">Screen Server configuration options.</param>
        /// <param name="approvedNameValidator">Optional allowlist validator enforcing approved Danish first names on score submission.</param>
        public SubmitScoreCommandHandler(
                IHighscoreServiceClient highscoreClient,
                ILeaderboardQueryService leaderboardService,
                IHubConnectivityState connectivityState,
                ILocalPackageStore packageStore,
                PlayerNameSanitizer nameSanitizer,
                IOptions<ScreenServerOptions> options,
                IApprovedPlayerNameValidator? approvedNameValidator = null)
        {
                ArgumentNullException.ThrowIfNull(argument: highscoreClient);
                ArgumentNullException.ThrowIfNull(argument: leaderboardService);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);
                ArgumentNullException.ThrowIfNull(argument: packageStore);
                ArgumentNullException.ThrowIfNull(argument: nameSanitizer);
                ArgumentNullException.ThrowIfNull(argument: options);

                this._highscoreClient = highscoreClient;
                this._leaderboardService = leaderboardService;
                this._connectivityState = connectivityState;
                this._packageStore = packageStore;
                this._nameSanitizer = nameSanitizer;
                this._options = options;
                this._approvedNameValidator = approvedNameValidator;
        }

        /// <inheritdoc />
        public string CommandName => "SubmitScore";

        /// <inheritdoc />
        public async Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken)
        {
                // Merge active package initialState defaults for game configuration (gameId, rollingWindowHours, topN)
                // while keeping per-round player inputs strictly scoped to the incoming payload.
                IReadOnlyDictionary<string, object?> effectivePayload = PackageInitialStateReader.MergeWithPackageDefaults(
                        payload: payload,
                        implementationJson: this._packageStore.CurrentPackage?.ResolvedImplementationJson);

                // Preserve omitted age as null and blank names ("Spil uden navn" or timed-out rounds) as null so they count in stats without appearing on the leaderboard.
                Guid gameId = CommandPayloadReader.ResolveGameId(payload: effectivePayload, defaultGameId: this._options.Value.DefaultGameId);
                bool isTimedOut = CommandPayloadReader.ReadBool(payload: payload, key: "isTimedOut", fallback: false);
                string? rawName = CommandPayloadReader.ReadString(payload: payload, key: "playerName");
                string? sanitizedName = this.ResolveApprovedPlayerName(rawName: rawName);
                int? rawAge = CommandPayloadReader.ReadNullableInt(payload: payload, key: "playerAge");
                int? age = rawAge.HasValue ? Math.Clamp(value: rawAge.Value, min: 1, max: 120) : null;
                int score = CommandPayloadReader.ReadInt(payload: payload, key: "score", fallback: 0);
                int? rollingWindowHours = CommandPayloadReader.ResolveRollingWindowHours(payload: effectivePayload);
                int? leaderboardSize = CommandPayloadReader.ResolveLeaderboardSize(payload: effectivePayload);
                IReadOnlyList<ItemThrowRequest>? itemThrows = ItemThrowPayloadParser.Parse(payload: payload);

                RecordHighscoreRequest recordRequest = new(
                        Id: null,
                        Name: sanitizedName,
                        Age: age,
                        Score: score,
                        SenderMacAddress: this._options.Value.MacAddress,
                        GameId: gameId,
                        PlayedAtUtc: null,
                        IsTimedOut: isTimedOut,
                        ItemThrows: itemThrows,
                        RollingWindowHours: rollingWindowHours);

                // HighscoreServiceClient routes Hub-first via Reverse Proxy and falls back to local Screen SQLite on outage.
                HighscoreResponse? recorded;
                try
                {
                        recorded = await this._highscoreClient.RecordAsync(
                                request: recordRequest,
                                cancellationToken: cancellationToken);
                }
                catch (Exception ex) when (ex is HighscoreServiceApiException or HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
                {
                        // Never throw an unhandled 500 back to the kiosk at 0 s; degrade gracefully so the player still reaches the highscore screen.
                        string fallbackName = sanitizedName ?? string.Empty;
                        Dictionary<string, object?> fallbackState = new(comparer: StringComparer.Ordinal)
                        {
                                ["playerName"] = fallbackName,
                                ["sanitizedPlayerName"] = fallbackName,
                                ["playerRank"] = null,
                                ["lastSubmitStatus"] = "Score could not be saved",
                                ["isOffline"] = true
                        };

                        return new HostCommandResponse(
                                Succeeded: false,
                                IsOffline: true,
                                StateUpdates: fallbackState,
                                DataSources: new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>>(comparer: StringComparer.Ordinal),
                                ErrorMessage: ex.Message);
                }

                // Refresh leaderboard immediately so DataSources reflects the guest's newly recorded score.
                IReadOnlyList<IReadOnlyDictionary<string, object>> leaderboard = await this._leaderboardService.LoadLeaderboardAsync(
                        gameId: gameId,
                        lastHours: rollingWindowHours,
                        pageSize: leaderboardSize,
                        cancellationToken: cancellationToken);

                // Sync both playerName and sanitizedPlayerName so the kiosk Leaderboard's HighlightValue ("{{playerName}}")
                // matches the exact trimmed/sanitized name stored in DataSources["leaderboard"].
                string resolvedPlayerName = recorded.Name ?? sanitizedName ?? string.Empty;
                Dictionary<string, object?> stateUpdates = new(comparer: StringComparer.Ordinal)
                {
                        ["playerName"] = resolvedPlayerName,
                        ["sanitizedPlayerName"] = resolvedPlayerName,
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

        /// <summary>
        /// Normalizes and validates the submitted player name against the approved-names list (when configured),
        /// returning <c>null</c> for blank or unapproved names so slurs can never be persisted to the leaderboard.
        /// </summary>
        /// <param name="rawName">Raw player name from the kiosk payload.</param>
        /// <returns>Sanitized approved name, or <c>null</c> when blank or unapproved.</returns>
        private string? ResolveApprovedPlayerName(string? rawName)
        {
                if (string.IsNullOrWhiteSpace(value: rawName))
                {
                        return null;
                }

                if (this._approvedNameValidator is null)
                {
                        return this._nameSanitizer.Sanitize(rawName: rawName);
                }

                // Defense-in-depth: drop unapproved names at the host boundary even if a client bypasses ValidatePlayerName.
                if (!this._approvedNameValidator.TryMatchApprovedName(rawName: rawName, canonicalName: out string canonicalName))
                {
                        return null;
                }

                return this._nameSanitizer.Sanitize(rawName: canonicalName);
        }
}


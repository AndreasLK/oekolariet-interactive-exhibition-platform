namespace ScreenServer.Application.CommandHandlers.Kiosk;

using Microsoft.Extensions.Options;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Options;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>FetchLeaderboard</c> kiosk host command by querying ranked scores and updating <c>DataSources</c>.
/// </summary>
/// <remarks>
/// WHY: Forwards optional <c>rollingWindowHours</c>/<c>lastHours</c> and <c>topN</c> directly from the
/// EditorService-published UI payload so ScreenServer never hardcodes scoreboard sizing or window rules.
/// </remarks>
public sealed class FetchLeaderboardCommandHandler : IKioskCommandHandler
{
        private readonly ILeaderboardQueryService _leaderboardService;
        private readonly IHubConnectivityState _connectivityState;
        private readonly IOptions<ScreenServerOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="FetchLeaderboardCommandHandler"/>.
        /// </summary>
        /// <param name="leaderboardService">Leaderboard query service.</param>
        /// <param name="connectivityState">Live Hub connectivity state.</param>
        /// <param name="options">Screen Server configuration options.</param>
        public FetchLeaderboardCommandHandler(
                ILeaderboardQueryService leaderboardService,
                IHubConnectivityState connectivityState,
                IOptions<ScreenServerOptions> options)
        {
                ArgumentNullException.ThrowIfNull(argument: leaderboardService);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);
                ArgumentNullException.ThrowIfNull(argument: options);

                this._leaderboardService = leaderboardService;
                this._connectivityState = connectivityState;
                this._options = options;
        }

        /// <inheritdoc />
        public string CommandName => "FetchLeaderboard";

        /// <inheritdoc />
        public async Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken)
        {
                // Fall back to DefaultGameId when the JSON layout does not specify a per-screen gameId.
                Guid gameId = CommandPayloadReader.ResolveGameId(payload: payload, defaultGameId: this._options.Value.DefaultGameId);
                int? rollingWindowHours = CommandPayloadReader.ResolveRollingWindowHours(payload: payload);
                int? leaderboardSize = CommandPayloadReader.ResolveLeaderboardSize(payload: payload);
                IReadOnlyList<IReadOnlyDictionary<string, object>> leaderboard = await this._leaderboardService.LoadLeaderboardAsync(
                        gameId: gameId,
                        lastHours: rollingWindowHours,
                        pageSize: leaderboardSize,
                        cancellationToken: cancellationToken);

                // Push both the live connectivity flag and the refreshed leaderboard collection back to JsonUiRenderer.
                Dictionary<string, object?> stateUpdates = new(comparer: StringComparer.Ordinal)
                {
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


namespace ScreenServer.Application.CommandHandlers.Kiosk;

using Microsoft.Extensions.Options;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Options;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>FetchLeaderboard</c> kiosk host command by querying ranked scores and updating <c>DataSources</c>.
/// </summary>
/// <remarks>
/// WHY: Forwards optional <c>rollingWindowHours</c>/<c>lastHours</c> and <c>topN</c> directly from the
/// EditorService-published UI payload so ScreenServer never hardcodes scoreboard sizing or window rules.
/// When a startup request sends an empty payload, missing keys are filled from the active package's
/// <c>initialState</c> before falling back to <see cref="ScreenServerOptions.DefaultGameId"/>.
/// </remarks>
public sealed class FetchLeaderboardCommandHandler : IKioskCommandHandler
{
        private const string COMMAND_NAME = "FetchLeaderboard";
        private const string STATE_IS_OFFLINE = "isOffline";
        private const string DATA_SOURCE_LEADERBOARD = "leaderboard";

        private readonly ILeaderboardQueryService _leaderboardService;
        private readonly IHubConnectivityState _connectivityState;
        private readonly ILocalPackageStore _packageStore;
        private readonly IOptions<ScreenServerOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="FetchLeaderboardCommandHandler"/>.
        /// </summary>
        /// <param name="leaderboardService">Leaderboard query service.</param>
        /// <param name="connectivityState">Live Hub connectivity state.</param>
        /// <param name="packageStore">Local package store used to resolve active package <c>initialState</c> defaults.</param>
        /// <param name="options">Screen Server configuration options.</param>
        public FetchLeaderboardCommandHandler(
                ILeaderboardQueryService leaderboardService,
                IHubConnectivityState connectivityState,
                ILocalPackageStore packageStore,
                IOptions<ScreenServerOptions> options)
        {
                ArgumentNullException.ThrowIfNull(argument: leaderboardService);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);
                ArgumentNullException.ThrowIfNull(argument: packageStore);
                ArgumentNullException.ThrowIfNull(argument: options);

                this._leaderboardService = leaderboardService;
                this._connectivityState = connectivityState;
                this._packageStore = packageStore;
                this._options = options;
        }

        /// <inheritdoc />
        public string CommandName => COMMAND_NAME;

        /// <inheritdoc />
        public async Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken)
        {
                // Merge active package initialState defaults beneath the incoming payload so startup fetches
                // (which send an empty payload) still resolve the published game's gameId, window, and topN.
                IReadOnlyDictionary<string, object?> effectivePayload = PackageInitialStateReader.MergeWithPackageDefaults(
                        payload: payload,
                        implementationJson: this._packageStore.CurrentPackage?.ResolvedImplementationJson);

                // Fall back to DefaultGameId only when neither the payload nor the active package specifies gameId.
                Guid gameId = CommandPayloadReader.ResolveGameId(payload: effectivePayload, defaultGameId: this._options.Value.DefaultGameId);
                int? rollingWindowHours = CommandPayloadReader.ResolveRollingWindowHours(payload: effectivePayload);
                int? leaderboardSize = CommandPayloadReader.ResolveLeaderboardSize(payload: effectivePayload);
                IReadOnlyList<IReadOnlyDictionary<string, object>> leaderboard = await this._leaderboardService.LoadLeaderboardAsync(
                        gameId: gameId,
                        lastHours: rollingWindowHours,
                        pageSize: leaderboardSize,
                        cancellationToken: cancellationToken);

                // Push both the live connectivity flag and the refreshed leaderboard collection back to JsonUiRenderer.
                Dictionary<string, object?> stateUpdates = new(comparer: StringComparer.Ordinal)
                {
                        [STATE_IS_OFFLINE] = this._connectivityState.IsOffline
                };

                Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>> dataSources = new(comparer: StringComparer.Ordinal)
                {
                        [DATA_SOURCE_LEADERBOARD] = leaderboard
                };

                return new HostCommandResponse(
                        Succeeded: true,
                        IsOffline: this._connectivityState.IsOffline,
                        StateUpdates: stateUpdates,
                        DataSources: dataSources);
        }
}


namespace ScreenServer.Application.CommandHandlers.Kiosk;

using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles the <c>SetGuestSession</c> kiosk host command so JSON layouts can lock out non-forced UI updates during active gameplay.
/// </summary>
public sealed class SetGuestSessionCommandHandler : IKioskCommandHandler
{
        private readonly ILocalPackageStore _packageStore;
        private readonly IHubConnectivityState _connectivityState;

        /// <summary>
        /// Initializes a new instance of <see cref="SetGuestSessionCommandHandler"/>.
        /// </summary>
        /// <param name="packageStore">Local package store managing deferred activation.</param>
        /// <param name="connectivityState">Live Hub connectivity state.</param>
        public SetGuestSessionCommandHandler(
                ILocalPackageStore packageStore,
                IHubConnectivityState connectivityState)
        {
                ArgumentNullException.ThrowIfNull(argument: packageStore);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);

                this._packageStore = packageStore;
                this._connectivityState = connectivityState;
        }

        /// <inheritdoc />
        public string CommandName => "SetGuestSession";

        /// <inheritdoc />
        public async Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken)
        {
                bool isGuestActive = CommandPayloadReader.ReadBool(
                        payload: payload,
                        key: "isGuestActive",
                        fallback: false);

                // Marking a session active defers non-forced UI swaps until the guest finishes, while force=true still overrides.
                await this._packageStore.SetGuestActiveAsync(
                        isGuestActive: isGuestActive,
                        cancellationToken: cancellationToken);

                // Sync both flags back to JsonUiRenderer state so UI templates can display whether remote updates are currently locked.
                Dictionary<string, object?> stateUpdates = new(comparer: StringComparer.Ordinal)
                {
                        ["isGuestActive"] = this._packageStore.IsGuestActive,
                        ["canAcceptChanges"] = !this._packageStore.IsGuestActive
                };

                return new HostCommandResponse(
                        Succeeded: true,
                        IsOffline: this._connectivityState.IsOffline,
                        StateUpdates: stateUpdates,
                        DataSources: new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>>());
        }
}

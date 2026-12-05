namespace ScreenServer.Application.CommandHandlers.Kiosk;

using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Dispatches incoming <c>JsonUiHostCommand</c> requests to the matching single-command <see cref="IKioskCommandHandler"/>.
/// </summary>
public sealed class KioskCommandRouter : IKioskCommandRouter
{
        private readonly IReadOnlyDictionary<string, IKioskCommandHandler> _handlers;
        private readonly IHubConnectivityState _connectivityState;

        /// <summary>
        /// Initializes a new instance of <see cref="KioskCommandRouter"/>.
        /// </summary>
        /// <param name="handlers">Registered single-command kiosk handlers.</param>
        /// <param name="connectivityState">Live Hub connectivity tracker.</param>
        public KioskCommandRouter(
                IEnumerable<IKioskCommandHandler> handlers,
                IHubConnectivityState connectivityState)
        {
                ArgumentNullException.ThrowIfNull(argument: handlers);
                ArgumentNullException.ThrowIfNull(argument: connectivityState);

                // Index handlers case-insensitively by logical command name so JSON layouts can invoke them without rigid casing.
                this._handlers = handlers.ToDictionary(
                        keySelector: static handler => handler.CommandName,
                        comparer: StringComparer.OrdinalIgnoreCase);
                this._connectivityState = connectivityState;
        }

        /// <inheritdoc />
        public async Task<HostCommandResponse> ExecuteAsync(
                HostCommandRequest request,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: request);

                if (!this._handlers.TryGetValue(key: request.Command, value: out IKioskCommandHandler? handler))
                {
                        // Return a structured HostCommandResponse instead of throwing 400 so the Kiosk UI stays responsive and surfaces the error.
                        return new HostCommandResponse(
                                Succeeded: false,
                                IsOffline: this._connectivityState.IsOffline,
                                StateUpdates: new Dictionary<string, object?>(),
                                DataSources: new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>>(),
                                ErrorMessage: $"Unsupported host command '{request.Command}'.");
                }

                // Normalize missing payload to an empty dictionary so individual handlers never need null checks.
                IReadOnlyDictionary<string, object?> payload = request.Payload
                        ?? new Dictionary<string, object?>(comparer: StringComparer.OrdinalIgnoreCase);

                return await handler.HandleAsync(payload: payload, cancellationToken: cancellationToken);
        }
}


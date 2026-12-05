namespace ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;

using ScreenServer.Facade.Dtos;

/// <summary>
/// Routes incoming <c>JsonUiHostCommand</c> requests to the matching <see cref="IKioskCommandHandler"/>.
/// </summary>
public interface IKioskCommandRouter
{
        /// <summary>
        /// Dispatches a kiosk host command and returns updated session state and data sources.
        /// </summary>
        /// <param name="request">Incoming host command and payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Host-resolved state updates, data sources, and live offline status.</returns>
        public Task<HostCommandResponse> ExecuteAsync(
                HostCommandRequest request,
                CancellationToken cancellationToken);
}


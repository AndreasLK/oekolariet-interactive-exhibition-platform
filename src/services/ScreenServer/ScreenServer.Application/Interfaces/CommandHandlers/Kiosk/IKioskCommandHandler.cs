namespace ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;

using ScreenServer.Facade.Dtos;

/// <summary>
/// Handles a single named <c>JsonUiHostCommand</c> emitted by the Kiosk UI.
/// </summary>
public interface IKioskCommandHandler
{
        /// <summary>
        /// Gets the exact command name handled by this instance (e.g., <c>SubmitScore</c>).
        /// </summary>
        public string CommandName { get; }

        /// <summary>
        /// Executes the kiosk host command and returns updated UI state and <c>DataSources</c>.
        /// </summary>
        /// <param name="payload">Key-value payload from the UI session state.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The host-resolved command response.</returns>
        public Task<HostCommandResponse> HandleAsync(
                IReadOnlyDictionary<string, object?> payload,
                CancellationToken cancellationToken);
}


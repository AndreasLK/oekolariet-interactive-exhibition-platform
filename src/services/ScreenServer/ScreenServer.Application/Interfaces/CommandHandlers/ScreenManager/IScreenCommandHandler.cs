namespace ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;

using ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Handles a single Screen Manager command type (e.g., <c>UpdateUi</c> or <c>Reload</c>).
/// </summary>
public interface IScreenCommandHandler
{
        /// <summary>
        /// Gets the Screen Manager command type handled by this instance.
        /// </summary>
        public string CommandType { get; }

        /// <summary>
        /// Executes the Screen Manager command and returns a human-readable outcome message.
        /// </summary>
        /// <param name="command">The leased or directly forwarded command.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Execution summary message for acknowledgement.</returns>
        public Task<string> HandleAsync(
                ScreenCommandResponse command,
                CancellationToken cancellationToken);
}


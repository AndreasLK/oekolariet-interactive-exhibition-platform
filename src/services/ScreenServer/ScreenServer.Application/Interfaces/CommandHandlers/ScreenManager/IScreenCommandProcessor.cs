namespace ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;

using ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Deduplicates, executes, and acknowledges Screen Manager commands.
/// </summary>
public interface IScreenCommandProcessor
{
        /// <summary>
        /// Processes a batch of pending commands returned from a Screen Manager heartbeat.
        /// </summary>
        /// <param name="screenId">Current screen identifier.</param>
        /// <param name="commands">Pending commands leased by Screen Manager.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous batch processing.</returns>
        public Task ProcessPendingBatchAsync(
                Guid screenId,
                IReadOnlyList<ScreenCommandResponse> commands,
                CancellationToken cancellationToken);

        /// <summary>
        /// Executes a single Screen Manager command idempotently and reports the outcome back to Screen Manager.
        /// </summary>
        /// <param name="screenId">Current screen identifier.</param>
        /// <param name="command">The command to execute.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>True if executed or already processed; false on failure.</returns>
        public Task<bool> ExecuteAndAcknowledgeAsync(
                Guid screenId,
                ScreenCommandResponse command,
                CancellationToken cancellationToken);
}


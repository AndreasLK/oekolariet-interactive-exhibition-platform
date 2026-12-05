namespace ScreenServer.Application.CommandHandlers.ScreenManager;

using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;
using ScreenServer.Domain.Exceptions;

/// <summary>
/// Deduplicates, dispatches, and acknowledges Screen Manager commands via single-command handlers.
/// </summary>
public sealed class ScreenCommandProcessor : IScreenCommandProcessor
{
        /// <summary>
        /// Thread-safe deduplication set of processed command IDs (value byte is unused; ConcurrentDictionary acts as a ConcurrentHashSet).
        /// </summary>
        private readonly ConcurrentDictionary<Guid, byte> _processedCommandIds = new();
        private readonly IReadOnlyDictionary<string, IScreenCommandHandler> _handlers;
        private readonly IScreenManagerClient _screenManagerClient;
        private readonly ILogger<ScreenCommandProcessor> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenCommandProcessor"/>.
        /// </summary>
        /// <param name="handlers">Registered single-command Screen Manager handlers.</param>
        /// <param name="screenManagerClient">Screen Manager SDK client for acknowledgements.</param>
        /// <param name="logger">Structured logger.</param>
        public ScreenCommandProcessor(
                IEnumerable<IScreenCommandHandler> handlers,
                IScreenManagerClient screenManagerClient,
                ILogger<ScreenCommandProcessor> logger)
        {
                ArgumentNullException.ThrowIfNull(argument: handlers);
                ArgumentNullException.ThrowIfNull(argument: screenManagerClient);
                ArgumentNullException.ThrowIfNull(argument: logger);

                // Index command handlers by Screen Manager CommandType (e.g., "UpdateUi", "Reload") for O(1) dispatch.
                this._handlers = handlers.ToDictionary(
                        keySelector: static handler => handler.CommandType,
                        comparer: StringComparer.OrdinalIgnoreCase);
                this._screenManagerClient = screenManagerClient;
                this._logger = logger;
        }

        /// <inheritdoc />
        public async Task ProcessPendingBatchAsync(
                Guid screenId,
                IReadOnlyList<ScreenCommandResponse> commands,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: commands);

                // Execute leased commands sequentially in delivery order so later UpdateUi commands win over earlier ones.
                foreach (ScreenCommandResponse command in commands)
                {
                        await this.ExecuteAndAcknowledgeAsync(
                                screenId: screenId,
                                command: command,
                                cancellationToken: cancellationToken);
                }
        }

        /// <inheritdoc />
        public async Task<bool> ExecuteAndAcknowledgeAsync(
                Guid screenId,
                ScreenCommandResponse command,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: command);

                // Deduplicate across direct-push and heartbeat-lease paths so a slow push is never applied twice.
                if (!this._processedCommandIds.TryAdd(key: command.CommandId, value: 0))
                {
                        await this.TryAcknowledgeAsync(
                                screenId: screenId,
                                commandId: command.CommandId,
                                succeeded: true,
                                message: "Command already processed.",
                                cancellationToken: cancellationToken);
                        return true;
                }

                try
                {
                        // Unknown command types are acknowledged as ignored so Screen Manager does not endlessly re-lease them.
                        string resultMessage = this._handlers.TryGetValue(key: command.CommandType, value: out IScreenCommandHandler? handler)
                                ? await handler.HandleAsync(command: command, cancellationToken: cancellationToken)
                                : $"Ignored unsupported command '{command.CommandType}'.";

                        await this.TryAcknowledgeAsync(
                                screenId: screenId,
                                commandId: command.CommandId,
                                succeeded: true,
                                message: resultMessage,
                                cancellationToken: cancellationToken);
                        return true;
                }
                catch (Exception ex) when (ex is PackageIntegrityException or JsonException or HttpRequestException or InvalidOperationException)
                {
                        // Remove CommandId on recoverable/validation failure so an operator retry can re-attempt it;
                        // unexpected programmer errors still propagate so they are not silently swallowed as failed commands.
                        this._processedCommandIds.TryRemove(key: command.CommandId, value: out _);
                        this._logger.LogWarning(
                                exception: ex,
                                message: "Failed executing command {CommandId} ({CommandType}).",
                                command.CommandId,
                                command.CommandType);

                        await this.TryAcknowledgeAsync(
                                screenId: screenId,
                                commandId: command.CommandId,
                                succeeded: false,
                                message: ex.Message,
                                cancellationToken: cancellationToken);
                        return false;
                }
        }

        /// <summary>
        /// Best-effort acknowledgement back to Screen Manager; swallows transient network timeouts because the screen
        /// still keeps local deduplication state if Screen Manager re-leases the command later.
        /// </summary>
        /// <param name="screenId">Enrolled screen identifier.</param>
        /// <param name="commandId">Executed command identifier.</param>
        /// <param name="succeeded">Whether command execution succeeded.</param>
        /// <param name="message">Result or failure message recorded on Screen Manager.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous acknowledgement attempt.</returns>
        private async Task TryAcknowledgeAsync(
                Guid screenId,
                Guid commandId,
                bool succeeded,
                string message,
                CancellationToken cancellationToken)
        {
                try
                {
                        await this._screenManagerClient.AcknowledgeCommandAsync(
                                screenId: screenId,
                                commandId: commandId,
                                request: new AcknowledgeScreenCommandRequest(Succeeded: succeeded, ResultMessage: message),
                                cancellationToken: cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                {
                        // Ignore offline ack failures; ScreenCommandProcessor's dedup cache prevents double execution if re-delivered.
                        this._logger.LogDebug(
                                exception: ex,
                                message: "Unable to acknowledge command {CommandId} while Screen Manager is unreachable.",
                                commandId);
                }
        }
}


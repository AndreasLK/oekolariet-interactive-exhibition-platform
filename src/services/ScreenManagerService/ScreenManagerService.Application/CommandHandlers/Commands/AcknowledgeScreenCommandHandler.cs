using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Handles explicit acknowledgment of a queued command by an authenticated screen.
/// </summary>
/// <remarks>
/// Screens can acknowledge commands either inline on their next heartbeat via
/// <see cref="RecordScreenHeartbeatCommandHandler"/> (batch success-only) or explicitly through this handler
/// when they need to report failure diagnostics or an immediate outcome without waiting for the next heartbeat tick.
/// <para>
/// What we gain (Pros): Supports immediate failure reporting (<c>Succeeded = false</c>) with truncated diagnostic messages without bloating the periodic heartbeat contract.
/// What we lose (Cons): Requires an extra authenticated HTTP round-trip compared to piggybacking success acknowledgments onto the heartbeat payload.
/// </para>
/// </remarks>
public sealed class AcknowledgeScreenCommandHandler : IAcknowledgeScreenCommandHandler
{
        /// <summary>Repository used to load and persist queued <see cref="ScreenCommand"/> entities.</summary>
        private readonly IScreenCommandRepository _commandRepository;

        /// <summary>Clock abstraction used to record deterministic UTC acknowledgment timestamps.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="AcknowledgeScreenCommandHandler"/>.
        /// </summary>
        /// <param name="commandRepository">Repository for loading and persisting <see cref="ScreenCommand"/> records.</param>
        /// <param name="timeProvider">Time provider supplying the UTC acknowledgment timestamp.</param>
        public AcknowledgeScreenCommandHandler(IScreenCommandRepository commandRepository, TimeProvider timeProvider)
        {
                this._commandRepository = commandRepository;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Records the terminal execution outcome (succeeded or failed) for a queued screen command.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Loads the tracked <see cref="ScreenCommand"/> scoped to both <c>ScreenId</c> and <c>CommandId</c> so one screen cannot acknowledge another screen's command.
        /// 2. Delegates state transition (<c>Acknowledged</c> vs. <c>Failed</c>) and message truncation to <see cref="ScreenCommand.Acknowledge"/>.
        /// 3. Persists the updated command and projects it to <see cref="ScreenCommandDto"/>.
        /// </remarks>
        /// <param name="command">The acknowledgment payload containing the target screen, command identifier, success flag, and optional diagnostic message.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous database operations.</param>
        /// <returns>The updated <see cref="ScreenCommandDto"/> reflecting its final status and <c>AcknowledgedAtUtc</c>.</returns>
        /// <exception cref="ScreenNotFoundException">Thrown when no command matching both <c>ScreenId</c> and <c>CommandId</c> exists.</exception>
        public async Task<ScreenCommandDto> HandleAsync(
                AcknowledgeScreenRequest command,
                CancellationToken cancellationToken = default)
        {
                // Scope lookup by both ScreenId and CommandId to enforce tenant/device isolation at the persistence boundary.
                // Reuses ScreenNotFoundException so the global exception handler maps missing commands cleanly to HTTP 404.
                ScreenCommand entity = await this._commandRepository.FindByIdAsync(
                        screenId: command.ScreenId,
                        commandId: command.CommandId,
                        cancellationToken: cancellationToken)
                        ?? throw new ScreenNotFoundException(message: $"Command '{command.CommandId}' for screen '{command.ScreenId}' was not found.");

                // Apply the domain transition using the injected TimeProvider rather than DateTimeOffset.UtcNow for deterministic testing.
                // ScreenCommand.Acknowledge truncates overly long ResultMessage payloads to fit persistence limits without throwing,
                // and overwrites status/timestamps idempotently if a screen retries the same acknowledgment call.
                entity.Acknowledge(
                        succeeded: command.Succeeded,
                        resultMessage: command.ResultMessage,
                        utcNow: this._timeProvider.GetUtcNow());

                // Persist the tracked entity state change and project inline to the Facade DTO (kept local rather than a shared mapper because only two handlers project ScreenCommand).
                await this._commandRepository.SaveChangesAsync(cancellationToken: cancellationToken);
                return new ScreenCommandDto(
                        CommandId: entity.CommandId,
                        ScreenId: entity.ScreenId,
                        CommandType: entity.CommandType,
                        HttpMethod: entity.HttpMethod,
                        TargetPath: entity.TargetPath,
                        PayloadJson: entity.PayloadJson,
                        HeadersJson: entity.HeadersJson,
                        Status: entity.Status.ToString(),
                        ResultMessage: entity.ResultMessage,
                        CreatedAtUtc: entity.CreatedAtUtc,
                        ExpiresAtUtc: entity.ExpiresAtUtc,
                        DispatchedAtUtc: entity.DispatchedAtUtc,
                        AcknowledgedAtUtc: entity.AcknowledgedAtUtc,
                        IsForced: entity.IsForced);
        }
}


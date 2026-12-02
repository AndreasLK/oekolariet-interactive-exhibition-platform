using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Facade.Requests;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Dispatches requests directly to reachable screens or falls back to the off-LAN command queue.
/// </summary>
/// <remarks>
/// Non-standard hybrid command delivery: Attempts real-time HTTP forwarding when <see cref="Screen.CanAcceptChanges"/> is <see langword="true"/> (or <c>Force</c> is set), and transparently falls back to a SQL-backed command queue on busy or unreachable screens.
/// <para>
/// What we gain (Pros): Combines sub-second LAN responsiveness with reliable off-LAN delivery behind a single endpoint while protecting active exhibition visitors from mid-game interruptions.
/// What we lose (Cons): Callers must inspect <see cref="ForwardResultDto.DeliveredVia"/> and handle both immediate (<c>Direct</c>) and asynchronous (<c>Queued</c>) outcomes.
/// </para>
/// </remarks>
public sealed class DispatchScreenRequestCommandHandler : IDispatchScreenRequestCommandHandler
{
        /// <summary>Repository for verifying screen existence, approval state, readiness, and reachable URL.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Repository managing per-screen ContentService image allowlists prior to dispatch.</summary>
        private readonly IScreenAllowedAssetRepository _allowedAssetRepository;

        /// <summary>Clock abstraction for allowlist grant timestamps.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>Collaborator attempting immediate HTTP forwarding to LAN-reachable screens.</summary>
        private readonly ScreenDirectDispatcher _directDispatcher;

        /// <summary>Collaborator persisting fallback or queued <see cref="ScreenCommand"/> entries.</summary>
        private readonly ScreenCommandEnqueuer _commandEnqueuer;

        /// <summary>
        /// Initializes a new instance of <see cref="DispatchScreenRequestCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository used to load the target <see cref="Screen"/>.</param>
        /// <param name="allowedAssetRepository">Repository used to atomically replace per-screen allowed asset IDs.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        /// <param name="directDispatcher">Dispatcher used for immediate HTTP forwarding.</param>
        /// <param name="commandEnqueuer">Enqueuer used to persist queued <see cref="ScreenCommand"/> records.</param>
        public DispatchScreenRequestCommandHandler(
                IScreenRepository screenRepository,
                IScreenAllowedAssetRepository allowedAssetRepository,
                TimeProvider timeProvider,
                ScreenDirectDispatcher directDispatcher,
                ScreenCommandEnqueuer commandEnqueuer)
        {
                this._screenRepository = screenRepository;
                this._allowedAssetRepository = allowedAssetRepository;
                this._timeProvider = timeProvider;
                this._directDispatcher = directDispatcher;
                this._commandEnqueuer = commandEnqueuer;
        }

        /// <summary>
        /// Validates screen eligibility, optionally updates its image asset allowlist, and delivers the request
        /// either via direct HTTP push or the SQL-backed off-LAN command queue.
        /// </summary>
        /// <param name="command">The dispatch request specifying target screen, HTTP payload, delivery mode, optional TTL, and optional asset allowlist.</param>
        /// <param name="cancellationToken">A token to cancel database or outbound HTTP operations.</param>
        /// <returns>A <see cref="ForwardResultDto"/> describing whether delivery was <c>Direct</c> or <c>Queued</c>.</returns>
        /// <exception cref="ScreenNotFoundException">Thrown when <c>command.ScreenId</c> does not match any registered screen.</exception>
        /// <exception cref="ScreenNotApprovedException">Thrown when the target screen is <c>Pending</c> or <c>Revoked</c>.</exception>
        /// <exception cref="DomainValidationException">Thrown when <c>DeliveryMode</c> is unrecognized or queued command fields fail domain validation.</exception>
        /// <exception cref="ScreenBusyException">Thrown when <c>DeliveryMode</c> is <c>DirectOnly</c>, <c>Force</c> is <see langword="false"/>, and the screen reports <c>CanAcceptChanges = false</c>.</exception>
        /// <exception cref="DirectForwardFailedException">Thrown when <c>DeliveryMode</c> is <c>DirectOnly</c> and the screen has no reachable URL or the HTTP push fails.</exception>
        public async Task<ForwardResultDto> HandleAsync(
                DispatchScreenRequest command,
                CancellationToken cancellationToken = default)
        {
                // Load the target screen and enforce existence/approval precedence (404/403) before validating optional mode strings.
                Screen screen = await this._screenRepository.FindByIdAsync(screenId: command.ScreenId, cancellationToken: cancellationToken)
                        ?? throw new ScreenNotFoundException(screenId: command.ScreenId);

                if (screen.RegistrationStatus != ScreenRegistrationStatus.Approved)
                {
                        throw new ScreenNotApprovedException(screenId: command.ScreenId);
                }

                // Parse delivery mode BEFORE mutating the asset allowlist so invalid mode strings fail fast without leaving partial state behind.
                ForwardDeliveryMode mode = ParseDeliveryMode(rawMode: command.DeliveryMode);

                // Commit the updated asset allowlist before forwarding/queuing so a screen that immediately
                // requests images after receiving a direct push never hits a 403 race condition.
                // Trade-off: If DirectOnly subsequently throws ScreenBusyException or DirectForwardFailedException, the updated allowlist remains persisted.
                if (command.AllowedImageIds is not null)
                {
                        await this._allowedAssetRepository.ReplaceForScreenAsync(
                                screenId: command.ScreenId,
                                imageIds: command.AllowedImageIds,
                                grantedAtUtc: this._timeProvider.GetUtcNow(),
                                cancellationToken: cancellationToken);
                }

                // Gate disruptive changes when the screen has pulsed CanAcceptChanges=false unless Force=true is set.
                if (!command.Force && !screen.CanAcceptChanges)
                {
                        if (mode == ForwardDeliveryMode.DirectOnly)
                        {
                                throw new ScreenBusyException(screenId: command.ScreenId);
                        }

                        return await this._commandEnqueuer.EnqueueAsync(command: command, cancellationToken: cancellationToken);
                }

                // Honor explicit QueueOnly requests even when the screen is idle and LAN-reachable.
                if (mode == ForwardDeliveryMode.QueueOnly)
                {
                        return await this._commandEnqueuer.EnqueueAsync(command: command, cancellationToken: cancellationToken);
                }

                // Attempt real-time HTTP forwarding and transparently fall back to the queue unless DirectOnly was requested.
                return await this._directDispatcher.TryForwardAsync(
                                screen: screen,
                                command: command,
                                mode: mode,
                                cancellationToken: cancellationToken)
                        ?? await this._commandEnqueuer.EnqueueAsync(command: command, cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Parses an optional delivery mode string into <see cref="ForwardDeliveryMode"/>, defaulting to
        /// <see cref="ForwardDeliveryMode.DirectWithQueueFallback"/> when omitted.
        /// </summary>
        /// <param name="rawMode">Optional case-insensitive delivery mode name.</param>
        /// <returns>The parsed <see cref="ForwardDeliveryMode"/> value.</returns>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="rawMode"/> is non-empty and does not match a valid enum member.</exception>
        private static ForwardDeliveryMode ParseDeliveryMode(string? rawMode)
        {
                if (string.IsNullOrWhiteSpace(value: rawMode))
                {
                        return ForwardDeliveryMode.DirectWithQueueFallback;
                }

                if (Enum.TryParse<ForwardDeliveryMode>(value: rawMode.Trim(), ignoreCase: true, result: out ForwardDeliveryMode parsed))
                {
                        return parsed;
                }

                throw new DomainValidationException(message: $"Unsupported DeliveryMode '{rawMode}'.");
        }
}

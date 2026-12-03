using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Application.Options;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Domain.ValueObjects;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Handles high-frequency screen heartbeats, acknowledgments, and atomic command dispatch.
/// </summary>
/// <remarks>
/// Non-standard heartbeat multiplexing: Combines presence/IP/specs updates, <see cref="Screen.CanAcceptChanges"/> readiness signaling,
/// batch command acknowledgments, and lease-based command dispatch into a single HTTP heartbeat round-trip backed by set-based SQL updates.
/// <para>
/// What we gain (Pros): Eliminates extra readiness/polling endpoints and EF Core change-tracking overhead on frequent pulses, while allowing an exhibition screen finishing a visitor session to drain waiting commands in the very same heartbeat response.
/// What we lose (Cons): Couples readiness transitions to the heartbeat cadence unless the client triggers an immediate pulse, and relies on repository-level set-based SQL instead of loaded aggregate domain methods.
/// </para>
/// </remarks>
public sealed class RecordScreenHeartbeatCommandHandler : IRecordScreenHeartbeatCommandHandler
{
        /// <summary>Repository used for set-based heartbeat updates and existence/approval checks on failure.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Repository used to acknowledge completed commands and lease pending commands.</summary>
        private readonly IScreenCommandRepository _commandRepository;

        /// <summary>Configuration options supplying dispatch lease duration and per-heartbeat batch limits.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Clock abstraction supplying deterministic UTC timestamps across heartbeat, ack, and lease checks.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="RecordScreenHeartbeatCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository for updating screen heartbeat state.</param>
        /// <param name="commandRepository">Repository for acknowledging and leasing queued commands.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> governing lease timeout and batch size.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        public RecordScreenHeartbeatCommandHandler(
                IScreenRepository screenRepository,
                IScreenCommandRepository commandRepository,
                IOptions<ScreenManagerOptions> options,
                TimeProvider timeProvider)
        {
                this._screenRepository = screenRepository;
                this._commandRepository = commandRepository;
                this._options = options;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Records a screen heartbeat, acknowledges any completed command IDs, and returns newly leased pending commands.
        /// </summary>
        /// <remarks>
        /// Orchestration pipeline:
        /// 1. Capture a single <c>utcNow</c> timestamp and validate/convert optional <see cref="ScreenSpecs"/>.
        /// 2. Execute a set-based <c>UPDATE</c> via <see cref="IScreenRepository.RecordHeartbeatAsync"/> gated on <see cref="ScreenRegistrationStatus.Approved"/>.
        /// 3. If zero rows matched, perform a diagnostic read to distinguish unknown (<see cref="ScreenNotFoundException"/>) from unapproved/revoked (<see cref="ScreenNotApprovedException"/>).
        /// 4. If <c>AcknowledgedCommandIds</c> is non-empty, mark those dispatched commands as <c>Acknowledged</c> in one set-based batch update.
        /// 5. Atomically lease up to <see cref="ScreenManagerOptions.MaxCommandsPerHeartbeat"/> non-expired pending or lease-expired commands, filtering to <c>IsForced</c> commands only when <c>CanAcceptChanges</c> is <see langword="false"/>.
        /// </remarks>
        /// <param name="command">The heartbeat payload containing screen identity, network endpoints, readiness flag, optional specs, and acknowledged command IDs.</param>
        /// <param name="cancellationToken">A token to cancel database operations.</param>
        /// <returns>A <see cref="ScreenHeartbeatResultDto"/> with server UTC time, <c>Online</c> status, readiness echo, and leased commands.</returns>
        /// <exception cref="DomainValidationException">Thrown when provided <c>Specs</c> fail domain validation (e.g., non-positive resolution).</exception>
        /// <exception cref="ScreenNotFoundException">Thrown when <c>command.ScreenId</c> does not exist.</exception>
        /// <exception cref="ScreenNotApprovedException">Thrown when the screen exists but is <c>Pending</c> or <c>Revoked</c>.</exception>
        public async Task<ScreenHeartbeatResultDto> HandleAsync(
                RecordScreenHeartbeatRequest command,
                CancellationToken cancellationToken = default)
        {
                // Snapshot UTC once so heartbeat update, ack timestamps, and command lease expiry share one consistent clock reading.
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();

                // Fail-fast: Validate hardware/runtime specs before executing any database writes so invalid specs never update LastHeartbeatUtc.
                ScreenSpecs? specs = command.Specs is null
                        ? null
                        : new ScreenSpecs(
                                resolutionWidth: command.Specs.ResolutionWidth,
                                resolutionHeight: command.Specs.ResolutionHeight,
                                orientation: command.Specs.Orientation,
                                osInfo: command.Specs.OsInfo,
                                appVersion: command.Specs.AppVersion,
                                metadataJson: command.Specs.MetadataJson);

                // Non-standard design note: Readiness ("CanAcceptChanges") is piggybacked onto the existing heartbeat
                // pulse rather than exposed as a separate endpoint, executed via a tracking-free set-based UPDATE.
                bool updated = await this._screenRepository.RecordHeartbeatAsync(
                        screenId: command.ScreenId,
                        publicIpAddress: command.PublicIpAddress,
                        localIpAddress: command.LocalIpAddress,
                        reachableBaseUrl: command.ReachableBaseUrl,
                        appVersion: command.AppVersion,
                        specs: specs,
                        canAcceptChanges: command.CanAcceptChanges,
                        utcNow: utcNow,
                        cancellationToken: cancellationToken);

                // Only perform an extra SELECT on the failure path so the happy path stays write-only for the screen row.
                if (!updated)
                {
                        await this.ThrowForUnacceptedHeartbeatAsync(screenId: command.ScreenId, cancellationToken: cancellationToken);
                }

                // Acknowledge previously delivered commands BEFORE leasing the next batch so any command whose lease
                // just expired at utcNow is marked Acknowledged first and cannot be re-dispatched in the same heartbeat.
                if (command.AcknowledgedCommandIds is { Count: > 0 })
                {
                        await this._commandRepository.AcknowledgeBatchAsync(
                                screenId: command.ScreenId,
                                commandIds: command.AcknowledgedCommandIds,
                                utcNow: utcNow,
                                cancellationToken: cancellationToken);
                }

                // When a screen reports CanAcceptChanges=false (e.g., a child is mid-game), hold non-forced commands
                // in the queue and only dispatch commands explicitly marked IsForced=true.
                TimeSpan lease = TimeSpan.FromSeconds(seconds: this._options.Value.CommandDispatchLeaseSeconds);
                IReadOnlyList<ScreenCommand> dispatched = await this._commandRepository.DispatchPendingAsync(
                        screenId: command.ScreenId,
                        utcNow: utcNow,
                        dispatchLease: lease,
                        maxCount: this._options.Value.MaxCommandsPerHeartbeat,
                        onlyForcedCommands: !command.CanAcceptChanges,
                        cancellationToken: cancellationToken);

                // Project claimed commands to Facade DTOs while preserving repository priority ordering (IsForced, CreatedAtUtc).
                IReadOnlyList<ScreenCommandDto> commandDtos = dispatched
                        .Select(selector: entity => new ScreenCommandDto(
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
                                IsForced: entity.IsForced))
                        .ToList();

                return new ScreenHeartbeatResultDto(
                        ScreenId: command.ScreenId,
                        ServerTimeUtc: utcNow,
                        PresenceStatus: ScreenPresenceStatus.Online.ToString(),
                        PendingCommands: commandDtos,
                        CanAcceptChanges: command.CanAcceptChanges);
        }

        /// <summary>
        /// Queries the screen row after a rejected heartbeat update to raise the appropriate domain exception.
        /// </summary>
        /// <param name="screenId">The screen identifier whose heartbeat update matched zero approved rows.</param>
        /// <param name="cancellationToken">A token to cancel the fallback lookup.</param>
        /// <returns>Never returns normally; always throws.</returns>
        /// <exception cref="ScreenNotFoundException">Thrown when no screen with <paramref name="screenId"/> exists.</exception>
        /// <exception cref="ScreenNotApprovedException">Thrown when the screen exists but is not <see cref="ScreenRegistrationStatus.Approved"/>.</exception>
        private async Task ThrowForUnacceptedHeartbeatAsync(Guid screenId, CancellationToken cancellationToken)
        {
                Screen? existing = await this._screenRepository.FindByIdAsync(screenId: screenId, cancellationToken: cancellationToken);
                if (existing is null)
                {
                        throw new ScreenNotFoundException(screenId: screenId);
                }

                throw new ScreenNotApprovedException(screenId: screenId);
        }
}


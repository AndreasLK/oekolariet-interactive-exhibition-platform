using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Application.Options;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Handles administrative approval of an enrolled screen.
/// </summary>
/// <remarks>
/// Transitions a screen's registration lifecycle to <c>Approved</c> so it can authenticate with its bearer token,
/// send heartbeats, receive forwarded commands, and stream allowlisted assets.
/// </remarks>
public sealed class ApproveScreenCommandHandler : IApproveScreenCommandHandler
{
        /// <summary>Repository used to load and persist the target <see cref="Screen"/> aggregate.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Configuration options supplying <see cref="ScreenManagerOptions.HeartbeatTimeoutSeconds"/> for DTO presence projection.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Clock abstraction supplying deterministic UTC timestamps for approval and presence evaluation.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="ApproveScreenCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository for loading and saving <see cref="Screen"/> entities.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> used to compute effective presence.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        public ApproveScreenCommandHandler(
                IScreenRepository screenRepository,
                IOptions<ScreenManagerOptions> options,
                TimeProvider timeProvider)
        {
                this._screenRepository = screenRepository;
                this._options = options;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Approves the specified screen and returns its updated <see cref="ScreenDto"/> projection.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Loads the tracked <see cref="Screen"/> by <c>ScreenId</c> (throws <see cref="ScreenNotFoundException"/> if missing).
        /// 2. Invokes <see cref="Screen.Approve"/> (idempotent if already approved, or re-approves a revoked screen).
        /// 3. Persists the updated entity and projects it with its effective online/offline presence.
        /// </remarks>
        /// <param name="command">The approval request identifying the screen to approve.</param>
        /// <param name="cancellationToken">A token to cancel database operations.</param>
        /// <returns>The updated <see cref="ScreenDto"/> reflecting <c>Approved</c> registration status.</returns>
        /// <exception cref="ScreenNotFoundException">Thrown when no screen exists with <c>command.ScreenId</c>.</exception>
        public async Task<ScreenDto> HandleAsync(ApproveScreenRequest command, CancellationToken cancellationToken = default)
        {
                // Load tracked aggregate so domain state transition and ApprovedAtUtc invariant are enforced on the entity.
                Screen screen = await this._screenRepository.FindByIdAsync(screenId: command.ScreenId, cancellationToken: cancellationToken)
                        ?? throw new ScreenNotFoundException(screenId: command.ScreenId);

                // Use a single UTC snapshot for both the approval timestamp and effective presence projection.
                // Screen.Approve is idempotent if already Approved (refreshes ApprovedAtUtc) and supports re-approving a Revoked screen.
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();
                screen.Approve(utcNow: utcNow);
                await this._screenRepository.SaveChangesAsync(cancellationToken: cancellationToken);

                // Project using effective presence rather than raw stored PresenceStatus so newly approved screens
                // without a heartbeat still report Offline, and stale heartbeats accurately reflect Offline.
                TimeSpan timeout = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatTimeoutSeconds);
                ScreenPresenceStatus effectivePresence = screen.ResolveEffectivePresence(utcNow: utcNow, heartbeatTimeout: timeout);

                // Project inline to Facade DTOs (trade-off: keeps each lifecycle handler self-contained vs. extracting a shared mapper).
                ScreenSpecsDto specsDto = new ScreenSpecsDto(
                        ResolutionWidth: screen.Specs.ResolutionWidth,
                        ResolutionHeight: screen.Specs.ResolutionHeight,
                        Orientation: screen.Specs.Orientation,
                        OsInfo: screen.Specs.OsInfo,
                        AppVersion: screen.Specs.AppVersion,
                        MetadataJson: screen.Specs.MetadataJson);

                return new ScreenDto(
                        ScreenId: screen.ScreenId,
                        NodeId: screen.NodeId,
                        MacAddress: screen.MacAddress,
                        Name: screen.Name,
                        Location: screen.Location,
                        RegistrationStatus: screen.RegistrationStatus.ToString(),
                        PresenceStatus: effectivePresence.ToString(),
                        PublicIpAddress: screen.PublicIpAddress,
                        LocalIpAddress: screen.LocalIpAddress,
                        ReachableBaseUrl: screen.ReachableBaseUrl,
                        Specs: specsDto,
                        LastHeartbeatUtc: screen.LastHeartbeatUtc,
                        CreatedAtUtc: screen.CreatedAtUtc,
                        UpdatedAtUtc: screen.UpdatedAtUtc,
                        ApprovedAtUtc: screen.ApprovedAtUtc,
                        RevokedAtUtc: screen.RevokedAtUtc,
                        CanAcceptChanges: screen.CanAcceptChanges,
                        ReadinessUpdatedAtUtc: screen.ReadinessUpdatedAtUtc);
        }
}


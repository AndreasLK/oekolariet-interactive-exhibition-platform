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
/// Handles administrative revocation of a registered screen.
/// </summary>
/// <remarks>
/// Transitions the screen to <c>Revoked</c> and immediately clears its online presence in the domain model so
/// subsequent token validations, heartbeats, request dispatches, and asset streams reject the device.
/// </remarks>
public sealed class RevokeScreenCommandHandler : IRevokeScreenCommandHandler
{
        /// <summary>Repository used to load and persist the target <see cref="Screen"/> aggregate.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Configuration options supplying <see cref="ScreenManagerOptions.HeartbeatTimeoutSeconds"/> for DTO projection.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Clock abstraction supplying deterministic UTC timestamps for revocation and presence calculation.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="RevokeScreenCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository for loading and saving <see cref="Screen"/> entities.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> used for effective presence evaluation.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        public RevokeScreenCommandHandler(
                IScreenRepository screenRepository,
                IOptions<ScreenManagerOptions> options,
                TimeProvider timeProvider)
        {
                this._screenRepository = screenRepository;
                this._options = options;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Revokes the specified screen and returns its updated <see cref="ScreenDto"/> projection.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Loads the tracked <see cref="Screen"/> by <c>ScreenId</c> (throws <see cref="ScreenNotFoundException"/> if missing).
        /// 2. Calls <see cref="Screen.Revoke"/>, which sets <c>RegistrationStatus = Revoked</c>, forces <c>PresenceStatus = Offline</c>, and records <c>RevokedAtUtc</c>.
        /// 3. Persists changes and projects the entity to <see cref="ScreenDto"/>.
        /// </remarks>
        /// <param name="command">The revocation request identifying the target screen.</param>
        /// <param name="cancellationToken">A token to cancel database operations.</param>
        /// <returns>The updated <see cref="ScreenDto"/> reflecting <c>Revoked</c> status and <c>Offline</c> presence.</returns>
        /// <exception cref="ScreenNotFoundException">Thrown when no screen exists with <c>command.ScreenId</c>.</exception>
        public async Task<ScreenDto> HandleAsync(RevokeScreenRequest command, CancellationToken cancellationToken = default)
        {
                // Load tracked aggregate so revocation invariants and RevokedAtUtc timestamping execute in the domain layer.
                Screen screen = await this._screenRepository.FindByIdAsync(screenId: command.ScreenId, cancellationToken: cancellationToken)
                        ?? throw new ScreenNotFoundException(screenId: command.ScreenId);

                // Apply revocation using a single UTC timestamp shared with the DTO projection below.
                // Screen.Revoke is idempotent on already-revoked screens (refreshing RevokedAtUtc and UpdatedAtUtc).
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();
                screen.Revoke(utcNow: utcNow);
                await this._screenRepository.SaveChangesAsync(cancellationToken: cancellationToken);

                // Even if LastHeartbeatUtc is recent, Screen.ResolveEffectivePresence forces Offline for non-Approved screens.
                TimeSpan timeout = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatTimeoutSeconds);
                ScreenPresenceStatus effectivePresence = screen.ResolveEffectivePresence(utcNow: utcNow, heartbeatTimeout: timeout);

                // Project inline to Facade DTOs (kept local per lifecycle handler to avoid cross-handler coupling).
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


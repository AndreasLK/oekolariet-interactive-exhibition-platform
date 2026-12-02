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
/// Handles administrative updates to screen metadata and specifications.
/// </summary>
/// <remarks>
/// Allows operators to update display name, physical exhibition location, directly reachable LAN base URL, and
/// hardware/software <see cref="ScreenSpecs"/> regardless of whether the screen is currently <c>Pending</c>, <c>Approved</c>, or <c>Revoked</c>.
/// </remarks>
public sealed class UpdateScreenMetadataCommandHandler : IUpdateScreenMetadataCommandHandler
{
        /// <summary>Repository used to load and persist the target <see cref="Screen"/> aggregate.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Configuration options supplying <see cref="ScreenManagerOptions.HeartbeatTimeoutSeconds"/> for DTO projection.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Clock abstraction supplying deterministic UTC timestamps for modification tracking and presence evaluation.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="UpdateScreenMetadataCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository for loading and saving <see cref="Screen"/> entities.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> used to compute effective presence.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        public UpdateScreenMetadataCommandHandler(
                IScreenRepository screenRepository,
                IOptions<ScreenManagerOptions> options,
                TimeProvider timeProvider)
        {
                this._screenRepository = screenRepository;
                this._options = options;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Applies administrative metadata and specification updates to the specified screen.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Loads the tracked <see cref="Screen"/> by <c>ScreenId</c> (throws <see cref="ScreenNotFoundException"/> if missing).
        /// 2. Converts and validates optional <see cref="ScreenSpecsDto"/> to a domain <see cref="ScreenSpecs"/> value object.
        /// 3. Delegates field normalization, length validation, and partial spec preservation to <see cref="Screen.UpdateMetadata"/>.
        /// 4. Persists changes and projects the updated entity with effective presence.
        /// </remarks>
        /// <param name="command">The metadata update payload for the target screen.</param>
        /// <param name="cancellationToken">A token to cancel database operations.</param>
        /// <returns>The updated <see cref="ScreenDto"/> projection.</returns>
        /// <exception cref="ScreenNotFoundException">Thrown when no screen exists with <c>command.ScreenId</c>.</exception>
        /// <exception cref="DomainValidationException">Thrown when metadata strings or resolution specs exceed domain constraints.</exception>
        public async Task<ScreenDto> HandleAsync(
                UpdateScreenMetadataRequest command,
                CancellationToken cancellationToken = default)
        {
                // Load tracked aggregate so domain length checks and UpdatedAtUtc invariants execute consistently.
                Screen screen = await this._screenRepository.FindByIdAsync(screenId: command.ScreenId, cancellationToken: cancellationToken)
                        ?? throw new ScreenNotFoundException(screenId: command.ScreenId);

                // Validate optional ScreenSpecs before mutating the aggregate so invalid payloads leave the entity untouched.
                // Metadata edits are allowed in any RegistrationStatus so admins can configure Pending or Revoked screens prior to approval.
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();
                ScreenSpecs? specs = command.Specs is null
                        ? null
                        : new ScreenSpecs(
                                resolutionWidth: command.Specs.ResolutionWidth,
                                resolutionHeight: command.Specs.ResolutionHeight,
                                orientation: command.Specs.Orientation,
                                osInfo: command.Specs.OsInfo,
                                appVersion: command.Specs.AppVersion,
                                metadataJson: command.Specs.MetadataJson);

                // Passing null specs preserves existing ScreenSpecs; non-null fields overwrite previous metadata.
                screen.UpdateMetadata(
                        name: command.Name,
                        location: command.Location,
                        reachableBaseUrl: command.ReachableBaseUrl,
                        specs: specs,
                        utcNow: utcNow);

                await this._screenRepository.SaveChangesAsync(cancellationToken: cancellationToken);

                // Project with effective presence rather than raw stored PresenceStatus in case the heartbeat already lapsed.
                TimeSpan timeout = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatTimeoutSeconds);
                ScreenPresenceStatus effectivePresence = screen.ResolveEffectivePresence(utcNow: utcNow, heartbeatTimeout: timeout);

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


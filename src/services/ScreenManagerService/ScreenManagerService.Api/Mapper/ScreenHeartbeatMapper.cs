using FacadeRequests = ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Mapper;

/// <summary>
/// Translates screen heartbeat contracts between the public <c>Sdk</c> wire models and internal <c>Facade</c>
/// commands/DTOs.
/// </summary>
public static class ScreenHeartbeatMapper
{
        /// <summary>
        /// Converts a screen heartbeat payload and resolved client IP into a
        /// <see cref="FacadeRequests.RecordScreenHeartbeatRequest"/> command.
        /// </summary>
        /// <param name="screenId">Authenticated screen identifier from the route and bearer token.</param>
        /// <param name="publicIpAddress">Normalized client IP resolved by <see cref="Common.ClientIpResolver"/>, or <see langword="null"/> if unavailable.</param>
        /// <param name="request">Heartbeat telemetry, readiness flag, and optional batch command acknowledgments.</param>
        /// <returns>A populated <see cref="FacadeRequests.RecordScreenHeartbeatRequest"/> command.</returns>
        public static FacadeRequests.RecordScreenHeartbeatRequest ToCommand(
                Guid screenId,
                string? publicIpAddress,
                RecordScreenHeartbeatRequest request)
        {
                string? reachableBaseUrl = ResolveReachableBaseUrl(
                        explicitBaseUrl: request.ReachableBaseUrl,
                        publicIpAddress: publicIpAddress,
                        kioskPort: request.KioskPort);

                return new FacadeRequests.RecordScreenHeartbeatRequest(
                        ScreenId: screenId,
                        PublicIpAddress: publicIpAddress,
                        LocalIpAddress: request.LocalIpAddress,
                        ReachableBaseUrl: reachableBaseUrl,
                        AppVersion: request.AppVersion,
                        Specs: ScreenRegistrationMapper.ToFacadeSpecs(contract: request.Specs),
                        AcknowledgedCommandIds: request.AcknowledgedCommandIds,
                        CanAcceptChanges: request.CanAcceptChanges);
        }

        private static string? ResolveReachableBaseUrl(
                string? explicitBaseUrl,
                string? publicIpAddress,
                int? kioskPort)
        {
                if (!string.IsNullOrWhiteSpace(value: explicitBaseUrl))
                {
                        return explicitBaseUrl.Trim().TrimEnd(trimChar: '/');
                }

                if (string.IsNullOrWhiteSpace(value: publicIpAddress) || kioskPort is not (>= 1 and <= 65535))
                {
                        return null;
                }

                string trimmedIp = publicIpAddress.Trim();
                string host = trimmedIp.Contains(value: ':', comparisonType: StringComparison.Ordinal)
                        && !trimmedIp.StartsWith(value: '[')
                        ? $"[{trimmedIp}]"
                        : trimmedIp;

                return $"http://{host}:{kioskPort.Value}";
        }

        /// <summary>
        /// Projects a <see cref="ScreenHeartbeatResultDto"/> into the HTTP <see cref="ScreenHeartbeatResponse"/>,
        /// including any pending queued commands for the screen to execute.
        /// </summary>
        /// <param name="dto">Heartbeat outcome returned by the application handler.</param>
        /// <returns>A <see cref="ScreenHeartbeatResponse"/> with server timestamp, presence status, and pending commands.</returns>
        public static ScreenHeartbeatResponse ToResponse(ScreenHeartbeatResultDto dto)
        {
                // Materialize pending commands into an eager list so JSON serialization never re-enumerates deferred queries.
                IReadOnlyList<ScreenCommandResponse> commands = dto.PendingCommands
                        .Select(selector: ScreenForwardingMapper.ToCommandResponse)
                        .ToList();

                return new ScreenHeartbeatResponse(
                        ScreenId: dto.ScreenId,
                        ServerTimeUtc: dto.ServerTimeUtc,
                        PresenceStatus: dto.PresenceStatus,
                        PendingCommands: commands,
                        CanAcceptChanges: dto.CanAcceptChanges);
        }
}


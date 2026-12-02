using FacadeRequests = ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Mapper;

/// <summary>
/// Translates screen enrollment, lifecycle, metadata, token validation, and lookup contracts between the public
/// <c>Sdk</c> wire models and internal <c>Facade</c> commands/DTOs.
/// </summary>
public static class ScreenRegistrationMapper
{
        /// <summary>
        /// Converts an <see cref="EnrollScreenRequest"/> into a <see cref="FacadeRequests.EnrollScreenRequest"/> command.
        /// </summary>
        /// <param name="request">Incoming enrollment payload submitted by a kiosk screen.</param>
        /// <returns>A populated <see cref="FacadeRequests.EnrollScreenRequest"/> command.</returns>
        public static FacadeRequests.EnrollScreenRequest ToCommand(EnrollScreenRequest request)
        {
                return new FacadeRequests.EnrollScreenRequest(
                        NodeId: request.NodeId,
                        MacAddress: request.MacAddress,
                        Name: request.Name,
                        Location: request.Location,
                        LocalIpAddress: request.LocalIpAddress,
                        ReachableBaseUrl: request.ReachableBaseUrl,
                        Specs: ToFacadeSpecs(contract: request.Specs));
        }

        /// <summary>
        /// Converts an <see cref="UpdateScreenMetadataRequest"/> and route <paramref name="screenId"/> into a
        /// <see cref="FacadeRequests.UpdateScreenMetadataRequest"/> command.
        /// </summary>
        /// <param name="screenId">Target screen identifier from the route.</param>
        /// <param name="request">Partial metadata update payload from an administrator.</param>
        /// <returns>A populated <see cref="FacadeRequests.UpdateScreenMetadataRequest"/> command.</returns>
        public static FacadeRequests.UpdateScreenMetadataRequest ToCommand(Guid screenId, UpdateScreenMetadataRequest request)
        {
                return new FacadeRequests.UpdateScreenMetadataRequest(
                        ScreenId: screenId,
                        Name: request.Name,
                        Location: request.Location,
                        ReachableBaseUrl: request.ReachableBaseUrl,
                        Specs: ToFacadeSpecs(contract: request.Specs));
        }

        /// <summary>
        /// Projects a <see cref="ScreenEnrollmentOutcomeDto"/> into an <see cref="EnrollScreenResponse"/>.
        /// </summary>
        /// <param name="dto">Enrollment outcome returned by the enrollment handler.</param>
        /// <returns>An <see cref="EnrollScreenResponse"/> carrying the secret on initial enrollment only.</returns>
        public static EnrollScreenResponse ToEnrollResponse(ScreenEnrollmentOutcomeDto dto)
        {
                return new EnrollScreenResponse(
                        ScreenId: dto.ScreenId,
                        NodeId: dto.NodeId,
                        RegistrationStatus: dto.RegistrationStatus,
                        Secret: dto.Secret,
                        IsNewRegistration: dto.IsNewRegistration);
        }

        /// <summary>
        /// Projects a <see cref="ScreenEnrollmentOutcomeDto"/> from secret rotation into a <see cref="RotateScreenSecretResponse"/>.
        /// </summary>
        /// <param name="dto">Secret-rotation outcome containing the newly minted plaintext secret.</param>
        /// <returns>A <see cref="RotateScreenSecretResponse"/> containing the rotated secret.</returns>
        public static RotateScreenSecretResponse ToRotateSecretResponse(ScreenEnrollmentOutcomeDto dto)
        {
                // Secret rotation always issues a fresh token; coalesce defensively to satisfy non-nullable response contract.
                return new RotateScreenSecretResponse(
                        ScreenId: dto.ScreenId,
                        NodeId: dto.NodeId,
                        RegistrationStatus: dto.RegistrationStatus,
                        Secret: dto.Secret ?? string.Empty);
        }

        /// <summary>
        /// Projects a <see cref="ScreenTokenValidationDto"/> into a <see cref="ValidateScreenTokenResponse"/>.
        /// </summary>
        /// <param name="dto">Validation outcome returned by the internal token validation handler.</param>
        /// <returns>A <see cref="ValidateScreenTokenResponse"/> indicating validity and screen identity.</returns>
        public static ValidateScreenTokenResponse ToValidateTokenResponse(ScreenTokenValidationDto dto)
        {
                return new ValidateScreenTokenResponse(
                        IsValid: dto.IsValid,
                        ScreenId: dto.ScreenId,
                        NodeId: dto.NodeId,
                        RegistrationStatus: dto.RegistrationStatus);
        }

        /// <summary>
        /// Projects a full <see cref="ScreenDto"/> into a public <see cref="ScreenResponse"/>.
        /// </summary>
        /// <param name="dto">Screen detail DTO from the query or lifecycle handler.</param>
        /// <returns>A <see cref="ScreenResponse"/> with registration, presence, network, hardware specs, and readiness fields.</returns>
        public static ScreenResponse ToScreenResponse(ScreenDto dto)
        {
                return new ScreenResponse(
                        ScreenId: dto.ScreenId,
                        NodeId: dto.NodeId,
                        MacAddress: dto.MacAddress,
                        Name: dto.Name,
                        Location: dto.Location,
                        RegistrationStatus: dto.RegistrationStatus,
                        PresenceStatus: dto.PresenceStatus,
                        PublicIpAddress: dto.PublicIpAddress,
                        LocalIpAddress: dto.LocalIpAddress,
                        ReachableBaseUrl: dto.ReachableBaseUrl,
                        Specs: new ScreenSpecsContract(
                                ResolutionWidth: dto.Specs.ResolutionWidth,
                                ResolutionHeight: dto.Specs.ResolutionHeight,
                                Orientation: dto.Specs.Orientation,
                                OsInfo: dto.Specs.OsInfo,
                                AppVersion: dto.Specs.AppVersion,
                                MetadataJson: dto.Specs.MetadataJson),
                        LastHeartbeatUtc: dto.LastHeartbeatUtc,
                        CreatedAtUtc: dto.CreatedAtUtc,
                        UpdatedAtUtc: dto.UpdatedAtUtc,
                        ApprovedAtUtc: dto.ApprovedAtUtc,
                        RevokedAtUtc: dto.RevokedAtUtc,
                        CanAcceptChanges: dto.CanAcceptChanges,
                        ReadinessUpdatedAtUtc: dto.ReadinessUpdatedAtUtc);
        }

        /// <summary>
        /// Projects a lightweight <see cref="ScreenEndpointDto"/> into a <see cref="ScreenEndpointResponse"/>.
        /// </summary>
        /// <param name="dto">Network endpoint and presence summary DTO.</param>
        /// <returns>A <see cref="ScreenEndpointResponse"/> used for direct forwarding and network diagnostics.</returns>
        public static ScreenEndpointResponse ToEndpointResponse(ScreenEndpointDto dto)
        {
                return new ScreenEndpointResponse(
                        ScreenId: dto.ScreenId,
                        NodeId: dto.NodeId,
                        MacAddress: dto.MacAddress,
                        PublicIpAddress: dto.PublicIpAddress,
                        LocalIpAddress: dto.LocalIpAddress,
                        ReachableBaseUrl: dto.ReachableBaseUrl,
                        PresenceStatus: dto.PresenceStatus,
                        RegistrationStatus: dto.RegistrationStatus,
                        LastHeartbeatUtc: dto.LastHeartbeatUtc);
        }

        /// <summary>
        /// Projects a paginated <see cref="PagedDto{T}"/> of <see cref="ScreenDto"/> items into a
        /// <see cref="PagedScreensResponse"/>.
        /// </summary>
        /// <param name="dto">Paged query result from <see cref="Application.Interfaces.Queries.IScreenQueries"/>.</param>
        /// <returns>A <see cref="PagedScreensResponse"/> with mapped screen items and pagination metadata.</returns>
        public static PagedScreensResponse ToPagedResponse(PagedDto<ScreenDto> dto)
        {
                return new PagedScreensResponse(
                        Items: dto.Items.Select(selector: ToScreenResponse).ToList(),
                        Page: dto.Page,
                        PageSize: dto.PageSize,
                        TotalCount: dto.TotalCount);
        }

        /// <summary>
        /// Converts an optional <see cref="ScreenSpecsContract"/> into a <see cref="ScreenSpecsDto"/>.
        /// </summary>
        /// <param name="contract">Optional hardware/software specification contract from the client.</param>
        /// <returns>The mapped <see cref="ScreenSpecsDto"/>, or <see langword="null"/> when <paramref name="contract"/> is <see langword="null"/>.</returns>
        public static ScreenSpecsDto? ToFacadeSpecs(ScreenSpecsContract? contract)
        {
                if (contract is null)
                {
                        return null;
                }

                return new ScreenSpecsDto(
                        ResolutionWidth: contract.ResolutionWidth,
                        ResolutionHeight: contract.ResolutionHeight,
                        Orientation: contract.Orientation,
                        OsInfo: contract.OsInfo,
                        AppVersion: contract.AppVersion,
                        MetadataJson: contract.MetadataJson);
        }
}


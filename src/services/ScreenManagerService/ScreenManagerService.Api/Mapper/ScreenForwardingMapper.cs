using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Mapper;

/// <summary>
/// Translates request-forwarding and command-acknowledgment contracts between the public <c>Sdk</c> wire models
/// and internal <c>Facade</c> commands/DTOs.
/// </summary>
public static class ScreenForwardingMapper
{
        /// <summary>
        /// Converts a public <see cref="ForwardScreenRequest"/> and route <paramref name="screenId"/> into a
        /// <see cref="DispatchScreenRequest"/> command, defaulting omitted HTTP method and delivery mode values.
        /// </summary>
        /// <param name="screenId">Target screen identifier from the route.</param>
        /// <param name="request">Incoming forwarding request body.</param>
        /// <returns>A populated <see cref="DispatchScreenRequest"/> command ready for the application handler.</returns>
        public static DispatchScreenRequest ToCommand(Guid screenId, ForwardScreenRequest request)
        {
                // Normalize nullable SDK request fields at the API boundary (Method -> POST, DeliveryMode -> DirectWithQueueFallback)
                // before constructing the non-nullable Facade command.
                return new DispatchScreenRequest(
                        ScreenId: screenId,
                        CommandType: request.CommandType,
                        HttpMethod: request.Method ?? "POST",
                        TargetPath: request.TargetPath,
                        PayloadJson: request.PayloadJson,
                        Headers: request.Headers,
                        DeliveryMode: request.DeliveryMode ?? "DirectWithQueueFallback",
                        TtlSeconds: request.TtlSeconds,
                        Force: request.Force,
                        AllowedImageIds: request.AllowedImageIds);
        }

        /// <summary>
        /// Converts a screen's command acknowledgment payload into an <see cref="AcknowledgeScreenRequest"/>.
        /// </summary>
        /// <param name="screenId">Target screen identifier verified against the caller's token claim.</param>
        /// <param name="commandId">Unique identifier of the queued command being acknowledged.</param>
        /// <param name="request">Acknowledgment outcome and optional diagnostic message.</param>
        /// <returns>A populated <see cref="AcknowledgeScreenRequest"/> command.</returns>
        public static AcknowledgeScreenRequest ToAckCommand(
                Guid screenId,
                Guid commandId,
                AcknowledgeScreenCommandRequest request)
        {
                return new AcknowledgeScreenRequest(
                        ScreenId: screenId,
                        CommandId: commandId,
                        Succeeded: request.Succeeded,
                        ResultMessage: request.ResultMessage);
        }

        /// <summary>
        /// Projects an application <see cref="ForwardResultDto"/> into the HTTP <see cref="ForwardScreenResponse"/> contract.
        /// </summary>
        /// <param name="dto">Outcome returned by the command dispatch handler.</param>
        /// <returns>A <see cref="ForwardScreenResponse"/> describing direct relay or queue placement.</returns>
        public static ForwardScreenResponse ToForwardResponse(ForwardResultDto dto)
        {
                return new ForwardScreenResponse(
                        DeliveredVia: dto.DeliveredVia,
                        UpstreamStatusCode: dto.UpstreamStatusCode,
                        ResponseBody: dto.ResponseBody,
                        CommandId: dto.CommandId,
                        CommandStatus: dto.CommandStatus);
        }

        /// <summary>
        /// Projects a persisted <see cref="ScreenCommandDto"/> into the public <see cref="ScreenCommandResponse"/> contract.
        /// </summary>
        /// <param name="dto">Command status DTO from the query or command handler.</param>
        /// <returns>A serialized-ready <see cref="ScreenCommandResponse"/>.</returns>
        public static ScreenCommandResponse ToCommandResponse(ScreenCommandDto dto)
        {
                return new ScreenCommandResponse(
                        CommandId: dto.CommandId,
                        ScreenId: dto.ScreenId,
                        CommandType: dto.CommandType,
                        HttpMethod: dto.HttpMethod,
                        TargetPath: dto.TargetPath,
                        PayloadJson: dto.PayloadJson,
                        HeadersJson: dto.HeadersJson,
                        Status: dto.Status,
                        ResultMessage: dto.ResultMessage,
                        CreatedAtUtc: dto.CreatedAtUtc,
                        ExpiresAtUtc: dto.ExpiresAtUtc,
                        DispatchedAtUtc: dto.DispatchedAtUtc,
                        AcknowledgedAtUtc: dto.AcknowledgedAtUtc,
                        IsForced: dto.IsForced);
        }
}


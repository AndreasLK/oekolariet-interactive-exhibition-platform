using System.Security.Claims;
using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Commands;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/{id}/commands/{commandId}/ack</c>, allowing an approved screen
/// to report execution success or failure for a queued command.
/// </summary>
public static class AcknowledgeScreenCommandEndpoint
{
        /// <summary>
        /// Maps the screen-authenticated command acknowledgment endpoint onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> configured with <see cref="ScreenAuthSetup.POLICY_SCREEN_ONLY"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Restrict acknowledgments to ScreenToken auth so admins or unrelated screens cannot spoof completion.
                // Explicit /ack complements batch AcknowledgedCommandIds on heartbeats by recording Succeeded + ResultMessage immediately.
                return group.MapPost(pattern: "/{id:guid}/commands/{commandId:guid}/ack", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_SCREEN_ONLY)
                        .Produces<ScreenCommandResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Verifies token-to-route screen ownership and records the screen's command acknowledgment outcome.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="commandId">Identifier of the command being acknowledged.</param>
        /// <param name="request">Execution result (<c>Succeeded</c> flag and optional <c>ResultMessage</c>).</param>
        /// <param name="user">Authenticated screen principal carrying <see cref="ClaimTypes.NameIdentifier"/>.</param>
        /// <param name="handler">Command handler transitioning the command status to Acknowledged or Failed.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>
        /// <c>403 Forbidden</c> when the token belongs to a different screen; otherwise <c>200 OK</c> with the updated
        /// <see cref="ScreenCommandResponse"/>.
        /// </returns>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when the command does not exist for screen <paramref name="id"/> (mapped to <c>404 Not Found</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                Guid commandId,
                AcknowledgeScreenCommandRequest request,
                ClaimsPrincipal user,
                IAcknowledgeScreenCommandHandler handler,
                CancellationToken cancellationToken)
        {
                // Enforce claim-to-route binding so Screen A cannot acknowledge or fail commands belonging to Screen B.
                // Return 403 Forbid (not 401) because the screen authenticated validly but lacks access to this route's ScreenId.
                string? claimId = user.FindFirstValue(claimType: ClaimTypes.NameIdentifier);
                if (!Guid.TryParse(input: claimId, result: out Guid authenticatedScreenId) || authenticatedScreenId != id)
                {
                        return Results.Forbid();
                }

                AcknowledgeScreenRequest command = ScreenForwardingMapper.ToAckCommand(
                        screenId: id,
                        commandId: commandId,
                        request: request);

                ScreenCommandDto result = await handler.HandleAsync(command: command, cancellationToken: cancellationToken);
                return Results.Ok(value: ScreenForwardingMapper.ToCommandResponse(dto: result));
        }
}


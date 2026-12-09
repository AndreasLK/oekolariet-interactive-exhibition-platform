using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.Queries;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Commands;

/// <summary>
/// Endpoint handler for <c>GET /api/v1/screens/{id}/commands/{commandId}</c>, allowing administrators to poll the
/// delivery and acknowledgment state of a previously queued command.
/// </summary>
public static class GetScreenCommandStatusEndpoint
{
        /// <summary>
        /// Maps the command status polling endpoint onto <paramref name="group"/> under
        /// <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> configured with publish authorization and OpenAPI metadata.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Pairs with the Location header emitted by ForwardScreenRequestEndpoint on 202 Accepted responses.
                return group.MapGet(pattern: "/{id:guid}/commands/{commandId:guid}", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthPolicies.POLICY_PUBLISH)
                        .Produces<ScreenCommandResponse>(statusCode: StatusCodes.Status200OK)
                        .Produces(statusCode: StatusCodes.Status404NotFound);
        }

        /// <summary>
        /// Retrieves the status of <paramref name="commandId"/> scoped to screen <paramref name="id"/>.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="commandId">Unique command identifier returned when the command was queued.</param>
        /// <param name="queries">Read-side query service for screen commands.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>
        /// <c>200 OK</c> with <see cref="ScreenCommandResponse"/> if found for <paramref name="id"/>; otherwise
        /// <c>404 Not Found</c>.
        /// </returns>
        private static async Task<IResult> HandleAsync(
                Guid id,
                Guid commandId,
                IScreenQueries queries,
                CancellationToken cancellationToken)
        {
                ScreenCommandDto? command = await queries.GetCommandStatusAsync(
                        screenId: id,
                        commandId: commandId,
                        cancellationToken: cancellationToken);

                // Return bare 404 when either the screen or command ID does not match to avoid leaking cross-screen command existence.
                return command is null
                        ? Results.NotFound()
                        : Results.Ok(value: ScreenForwardingMapper.ToCommandResponse(dto: command));
        }
}


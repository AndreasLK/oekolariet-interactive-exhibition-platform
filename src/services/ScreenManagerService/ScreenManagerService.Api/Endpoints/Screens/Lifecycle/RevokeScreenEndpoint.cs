using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/{id}/revoke</c>, immediately revoking a screen's registration
/// so subsequent <c>ScreenToken</c> requests fail authentication.
/// </summary>
public static class RevokeScreenEndpoint
{
        /// <summary>
        /// Maps the administrator-only screen revocation endpoint onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthSetup.POLICY_ADMIN"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Only administrators may revoke an approved or pending screen.
                return group.MapPost(pattern: "/{id:guid}/revoke", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_ADMIN)
                        .Produces<ScreenResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Revokes screen <paramref name="id"/> and returns the updated screen detail payload.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="handler">Command handler applying the revocation state transition.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> containing the revoked <see cref="ScreenResponse"/>.</returns>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when <paramref name="id"/> does not exist (mapped to <c>404 Not Found</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                IRevokeScreenCommandHandler handler,
                CancellationToken cancellationToken)
        {
                // Revoking takes effect immediately because ScreenTokenAuthenticationHandler checks DB status on every request.
                ScreenDto result = await handler.HandleAsync(
                        command: new RevokeScreenRequest(ScreenId: id),
                        cancellationToken: cancellationToken);

                return Results.Ok(value: ScreenRegistrationMapper.ToScreenResponse(dto: result));
        }
}


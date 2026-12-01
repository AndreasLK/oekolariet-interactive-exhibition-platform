using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/{id}/rotate-secret</c>, replacing a screen's stored secret hash
/// and returning the new one-time plaintext secret.
/// </summary>
public static class RotateScreenSecretEndpoint
{
        /// <summary>
        /// Maps the administrator-only screen secret rotation endpoint onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthSetup.POLICY_ADMIN"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Restrict secret rotation to administrators; old scr_ tokens are invalidated immediately upon DB update.
                return group.MapPost(pattern: "/{id:guid}/rotate-secret", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_ADMIN)
                        .Produces<RotateScreenSecretResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Generates and persists a fresh secret hash for screen <paramref name="id"/> and returns the new plaintext
        /// secret once.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="handler">Command handler generating, hashing, and persisting the rotated secret.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> containing the <see cref="RotateScreenSecretResponse"/> with the new secret.</returns>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when <paramref name="id"/> does not exist (mapped to <c>404 Not Found</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                IRotateScreenSecretCommandHandler handler,
                CancellationToken cancellationToken)
        {
                ScreenEnrollmentOutcomeDto result = await handler.HandleAsync(
                        command: new RotateScreenSecretRequest(ScreenId: id),
                        cancellationToken: cancellationToken);

                return Results.Ok(value: ScreenRegistrationMapper.ToRotateSecretResponse(dto: result));
        }
}


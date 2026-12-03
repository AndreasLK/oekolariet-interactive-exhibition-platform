using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using FacadeRequests = ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>PATCH /api/v1/screens/{id}</c>, allowing administrators to update display name,
/// exhibition location, reachable base URL, and hardware specifications.
/// </summary>
public static class UpdateScreenMetadataEndpoint
{
        /// <summary>
        /// Maps the administrator-only partial screen metadata update endpoint onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthSetup.POLICY_ADMIN"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Expose PATCH semantics for updating descriptive metadata without altering registration status or secret hashes.
                return group.MapPatch(pattern: "/{id:guid}", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_ADMIN)
                        .Produces<ScreenResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Applies metadata updates to screen <paramref name="id"/> and returns the updated screen representation.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="request">Metadata fields to update.</param>
        /// <param name="handler">Command handler validating and persisting the metadata changes.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> with the updated <see cref="ScreenResponse"/>.</returns>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when <paramref name="id"/> does not exist (mapped to <c>404 Not Found</c>).</exception>
        /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when supplied fields or specs violate domain length/value constraints (mapped to <c>400 Bad Request</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                UpdateScreenMetadataRequest request,
                IUpdateScreenMetadataCommandHandler handler,
                CancellationToken cancellationToken)
        {
                FacadeRequests.UpdateScreenMetadataRequest command = ScreenRegistrationMapper.ToCommand(screenId: id, request: request);
                ScreenDto result = await handler.HandleAsync(command: command, cancellationToken: cancellationToken);
                return Results.Ok(value: ScreenRegistrationMapper.ToScreenResponse(dto: result));
        }
}


using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.Queries;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>GET /api/v1/screens/{id}/endpoint</c>, returning a screen's lightweight IP,
/// reachable base URL, and presence status without full hardware specs.
/// </summary>
public static class GetScreenEndpointLookupEndpoint
{
        /// <summary>
        /// Maps the administrator-only lightweight screen endpoint lookup onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthSetup.POLICY_ADMIN"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Dedicated lightweight projection for callers that only need network routing and Online/Offline state.
                return group.MapGet(pattern: "/{id:guid}/endpoint", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_ADMIN)
                        .Produces<ScreenEndpointResponse>(statusCode: StatusCodes.Status200OK)
                        .Produces(statusCode: StatusCodes.Status404NotFound);
        }

        /// <summary>
        /// Fetches the network endpoint and presence projection for screen <paramref name="id"/>.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="queries">Read-side screen query service.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> with <see cref="ScreenEndpointResponse"/> if found; otherwise <c>404 Not Found</c>.</returns>
        private static async Task<IResult> HandleAsync(
                Guid id,
                IScreenQueries queries,
                CancellationToken cancellationToken)
        {
                ScreenEndpointDto? endpoint = await queries.GetScreenEndpointAsync(screenId: id, cancellationToken: cancellationToken);

                // Return 404 when no screen matches the supplied ScreenId.
                return endpoint is null
                        ? Results.NotFound()
                        : Results.Ok(value: ScreenRegistrationMapper.ToEndpointResponse(dto: endpoint));
        }
}


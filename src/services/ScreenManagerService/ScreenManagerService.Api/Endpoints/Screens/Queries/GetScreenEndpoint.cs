using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.Queries;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>GET /api/v1/screens/{id}</c>, returning full registration, presence, network, and
/// hardware details for a single screen.
/// </summary>
public static class GetScreenEndpoint
{
        /// <summary>
        /// Maps the single-screen detail lookup endpoint onto <paramref name="group"/> under
        /// <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Constrain {id:guid} so non-GUID segments (e.g., "by-mac" or "enroll") do not collide with this route.
                return group.MapGet(pattern: "/{id:guid}", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthPolicies.POLICY_PUBLISH)
                        .Produces<ScreenResponse>(statusCode: StatusCodes.Status200OK)
                        .Produces(statusCode: StatusCodes.Status404NotFound);
        }

        /// <summary>
        /// Fetches full screen details for <paramref name="id"/>.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="queries">Read-side screen query service.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> with <see cref="ScreenResponse"/> if found; otherwise <c>404 Not Found</c>.</returns>
        private static async Task<IResult> HandleAsync(
                Guid id,
                IScreenQueries queries,
                CancellationToken cancellationToken)
        {
                ScreenDto? screen = await queries.GetScreenAsync(screenId: id, cancellationToken: cancellationToken);

                // Return bare 404 for missing screen IDs instead of throwing an exception on standard read lookups.
                return screen is null
                        ? Results.NotFound()
                        : Results.Ok(value: ScreenRegistrationMapper.ToScreenResponse(dto: screen));
        }
}


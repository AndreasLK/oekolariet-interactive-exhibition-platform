using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.Queries;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>GET /api/v1/screens/by-mac/{macAddress}/endpoint</c>, resolving a screen's
/// network endpoint and presence state by hardware MAC address.
/// </summary>
public static class GetScreenEndpointByMacEndpoint
{
        /// <summary>
        /// Maps the administrator-only MAC-address endpoint lookup onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthSetup.POLICY_ADMIN"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Expose MAC-based lookup for provisioning scripts and operators that know hardware MACs rather than ScreenIds.
                return group.MapGet(pattern: "/by-mac/{macAddress}/endpoint", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_ADMIN)
                        .Produces<ScreenEndpointResponse>(statusCode: StatusCodes.Status200OK)
                        .Produces(statusCode: StatusCodes.Status404NotFound);
        }

        /// <summary>
        /// Looks up the lightweight network endpoint projection matching <paramref name="macAddress"/>.
        /// </summary>
        /// <param name="macAddress">Raw or formatted MAC address from the route (normalized by the query layer).</param>
        /// <param name="queries">Read-side screen query service.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> with <see cref="ScreenEndpointResponse"/> if found; otherwise <c>404 Not Found</c>.</returns>
        private static async Task<IResult> HandleAsync(
                string macAddress,
                IScreenQueries queries,
                CancellationToken cancellationToken)
        {
                ScreenEndpointDto? endpoint = await queries.GetScreenEndpointByMacAsync(
                        macAddress: macAddress,
                        cancellationToken: cancellationToken);

                // Return 404 when no screen matches the normalized MAC address.
                return endpoint is null
                        ? Results.NotFound()
                        : Results.Ok(value: ScreenRegistrationMapper.ToEndpointResponse(dto: endpoint));
        }
}


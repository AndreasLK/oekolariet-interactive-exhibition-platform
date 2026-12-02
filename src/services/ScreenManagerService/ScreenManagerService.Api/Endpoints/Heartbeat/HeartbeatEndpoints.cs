using Asp.Versioning.Builder;
using ScreenManagerService.Api.Common;

namespace ScreenManagerService.Api.Endpoints.Heartbeat;

/// <summary>
/// Thin group mapper for screen heartbeat telemetry and command-polling endpoints under
/// <see cref="ApiConstants.SCREENS_ROUTE_PREFIX"/>.
/// </summary>
public static class HeartbeatEndpoints
{
        /// <summary>
        /// Creates the v1 <c>Heartbeat</c> route group under <c>/api/v1/screens</c> and maps heartbeat endpoints.
        /// </summary>
        /// <param name="endpoints">The root endpoint route builder.</param>
        /// <param name="versionSet">The shared API version set for <c>v1</c>.</param>
        /// <returns>The same <see cref="IEndpointRouteBuilder"/> for chaining.</returns>
        public static IEndpointRouteBuilder MapHeartbeatEndpoints(this IEndpointRouteBuilder endpoints, ApiVersionSet versionSet)
        {
                // Attach all heartbeat routes to API v1 under /api/v{version:apiVersion}/screens with the "Heartbeat" OpenAPI tag.
                RouteGroupBuilder group = endpoints.MapGroup(prefix: ApiConstants.SCREENS_ROUTE_PREFIX)
                        .WithApiVersionSet(apiVersionSet: versionSet)
                        .MapToApiVersion(apiVersion: new Asp.Versioning.ApiVersion(majorVersion: 1))
                        .WithTags("Heartbeat");

                RecordScreenHeartbeatEndpoint.Map(group: group);
                return endpoints;
        }
}


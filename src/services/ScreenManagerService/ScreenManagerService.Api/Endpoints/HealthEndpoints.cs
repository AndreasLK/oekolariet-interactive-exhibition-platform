using Asp.Versioning.Builder;
using ScreenManagerService.Api.Common;

namespace ScreenManagerService.Api.Endpoints;

/// <summary>
/// Maps anonymous liveness probe endpoints for <c>ScreenManagerService.Api</c>.
/// </summary>
public static class HealthEndpoints
{
        /// <summary>
        /// Maps <c>GET /api/v1/health</c> as an anonymous liveness check for container orchestrators and reverse proxies.
        /// </summary>
        /// <param name="endpoints">The route builder to attach the health endpoint to.</param>
        /// <param name="versionSet">The shared API version set governing <c>/api/v{version:apiVersion}</c>.</param>
        /// <returns>The same <see cref="IEndpointRouteBuilder"/> for chaining.</returns>
        public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints, ApiVersionSet versionSet)
        {
                // Expose an unauthenticated, dependency-free liveness check so Docker/load-balancer probes stay cheap and always reachable.
                // Pros: Avoids orchestrator restart loops during transient SQL Server restarts.
                // Cons: Confirms API process liveness only, not downstream database or ContentService readiness.
                endpoints.MapGet(pattern: ApiConstants.HEALTH_ROUTE_PREFIX, handler: () => Results.Ok(value: new { Status = "Healthy" }))
                        .WithApiVersionSet(apiVersionSet: versionSet)
                        .MapToApiVersion(apiVersion: new Asp.Versioning.ApiVersion(majorVersion: 1))
                        .AllowAnonymous()
                        .WithTags("Health");

                return endpoints;
        }
}


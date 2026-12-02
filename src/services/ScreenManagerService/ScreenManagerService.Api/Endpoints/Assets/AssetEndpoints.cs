using Asp.Versioning.Builder;
using ScreenManagerService.Api.Common;

namespace ScreenManagerService.Api.Endpoints.Assets;

/// <summary>
/// Thin group mapper for screen asset streaming proxy endpoints under <see cref="ApiConstants.SCREENS_ROUTE_PREFIX"/>.
/// </summary>
public static class AssetEndpoints
{
        /// <summary>
        /// Creates the v1 <c>Assets</c> route group under <c>/api/v1/screens</c> and registers all asset proxy endpoints.
        /// </summary>
        /// <param name="endpoints">The root endpoint route builder.</param>
        /// <param name="versionSet">The shared API version set for <c>v1</c>.</param>
        /// <returns>The same <see cref="IEndpointRouteBuilder"/> for chaining.</returns>
        public static IEndpointRouteBuilder MapAssetEndpoints(this IEndpointRouteBuilder endpoints, ApiVersionSet versionSet)
        {
                // Bind all asset proxy routes to API v1 under /api/v{version:apiVersion}/screens and group them in OpenAPI under "Assets".
                RouteGroupBuilder group = endpoints.MapGroup(prefix: ApiConstants.SCREENS_ROUTE_PREFIX)
                        .WithApiVersionSet(apiVersionSet: versionSet)
                        .MapToApiVersion(apiVersion: new Asp.Versioning.ApiVersion(majorVersion: 1))
                        .WithTags("Assets");

                GetScreenAssetEndpoint.Map(group: group);
                return endpoints;
        }
}


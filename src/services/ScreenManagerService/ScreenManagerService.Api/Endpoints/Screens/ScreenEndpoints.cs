using Asp.Versioning.Builder;
using ScreenManagerService.Api.Common;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Thin group mapper for screen enrollment, approval/revocation lifecycle, secret rotation/validation, and
/// administrative query endpoints under <see cref="ApiConstants.SCREENS_ROUTE_PREFIX"/>.
/// </summary>
public static class ScreenEndpoints
{
        /// <summary>
        /// Creates the v1 <c>Screens</c> route group under <c>/api/v1/screens</c> and registers all screen registry endpoints.
        /// </summary>
        /// <param name="endpoints">The root endpoint route builder.</param>
        /// <param name="versionSet">The shared API version set for <c>v1</c>.</param>
        /// <returns>The same <see cref="IEndpointRouteBuilder"/> for chaining.</returns>
        public static IEndpointRouteBuilder MapScreenEndpoints(this IEndpointRouteBuilder endpoints, ApiVersionSet versionSet)
        {
                // Share /api/v{version:apiVersion}/screens across lifecycle, security, and query routes under the "Screens" OpenAPI tag.
                RouteGroupBuilder group = endpoints.MapGroup(prefix: ApiConstants.SCREENS_ROUTE_PREFIX)
                        .WithApiVersionSet(apiVersionSet: versionSet)
                        .MapToApiVersion(apiVersion: new Asp.Versioning.ApiVersion(majorVersion: 1))
                        .WithTags("Screens");

                // Register lifecycle state-transition endpoints (enroll, approve, revoke, rotate-secret, patch metadata).
                EnrollScreenEndpoint.Map(group: group);
                ApproveScreenEndpoint.Map(group: group);
                RevokeScreenEndpoint.Map(group: group);
                RotateScreenSecretEndpoint.Map(group: group);
                UpdateScreenMetadataEndpoint.Map(group: group);

                // Register internal service-to-service token verification endpoint.
                ValidateScreenTokenEndpoint.Map(group: group);

                // Register administrative listing and single-screen/endpoint lookup queries.
                ListScreensEndpoint.Map(group: group);
                GetScreenEndpoint.Map(group: group);
                GetScreenEndpointLookupEndpoint.Map(group: group);
                GetScreenEndpointByMacEndpoint.Map(group: group);
                return endpoints;
        }
}


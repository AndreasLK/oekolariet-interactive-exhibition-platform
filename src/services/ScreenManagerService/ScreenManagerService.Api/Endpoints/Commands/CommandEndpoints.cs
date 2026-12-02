using Asp.Versioning.Builder;
using ScreenManagerService.Api.Common;

namespace ScreenManagerService.Api.Endpoints.Commands;

/// <summary>
/// Thin group mapper for screen command forwarding, status polling, and acknowledgment endpoints under
/// <see cref="ApiConstants.SCREENS_ROUTE_PREFIX"/>.
/// </summary>
public static class CommandEndpoints
{
        /// <summary>
        /// Creates the v1 <c>Commands</c> route group under <c>/api/v1/screens</c> and registers all command-lifecycle endpoints.
        /// </summary>
        /// <param name="endpoints">The root endpoint route builder.</param>
        /// <param name="versionSet">The shared API version set for <c>v1</c>.</param>
        /// <returns>The same <see cref="IEndpointRouteBuilder"/> for chaining.</returns>
        public static IEndpointRouteBuilder MapCommandEndpoints(this IEndpointRouteBuilder endpoints, ApiVersionSet versionSet)
        {
                // Share the versioned /api/v{version:apiVersion}/screens prefix and group command endpoints under "Commands".
                RouteGroupBuilder group = endpoints.MapGroup(prefix: ApiConstants.SCREENS_ROUTE_PREFIX)
                        .WithApiVersionSet(apiVersionSet: versionSet)
                        .MapToApiVersion(apiVersion: new Asp.Versioning.ApiVersion(majorVersion: 1))
                        .WithTags("Commands");

                ForwardScreenRequestEndpoint.Map(group: group);
                AcknowledgeScreenCommandEndpoint.Map(group: group);
                GetScreenCommandStatusEndpoint.Map(group: group);
                return endpoints;
        }
}


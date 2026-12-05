namespace ScreenServer.Api.Endpoints.Health;

/// <summary>
/// Maps health check endpoints for the Screen Server API host.
/// </summary>
public static class HealthEndpoints
{
        /// <summary>
        /// Registers the <c>GET /api/v1/health</c> liveness endpoint.
        /// </summary>
        /// <param name="app">The endpoint route builder.</param>
        public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
        {
                ArgumentNullException.ThrowIfNull(argument: app);

                // Lightweight liveness probe used by Docker healthchecks and reverse proxies (no downstream dependencies checked).
                app.MapGet(
                        pattern: "/api/v1/health",
                        handler: static () => Results.Ok(value: new { Status = "Healthy" }))
                        .WithName(endpointName: "GetScreenServerHealth")
                        .Produces(statusCode: StatusCodes.Status200OK);
        }
}


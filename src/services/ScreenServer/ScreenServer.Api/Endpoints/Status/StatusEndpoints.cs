namespace ScreenServer.Api.Endpoints.Status;

using Microsoft.Extensions.Options;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Application.Options;
using ScreenServer.Domain.Entities;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Maps live Screen Server status endpoints polled by the Kiosk UI.
/// </summary>
public static class StatusEndpoints
{
        /// <summary>
        /// Registers <c>GET /api/screen/status</c>.
        /// </summary>
        /// <param name="app">The endpoint route builder.</param>
        public static void MapStatusEndpoints(this IEndpointRouteBuilder app)
        {
                ArgumentNullException.ThrowIfNull(argument: app);

                app.MapGet(
                        pattern: "/api/screen/status",
                        handler: HandleGetStatusAsync)
                        .WithName(endpointName: "GetScreenRuntimeStatus")
                        .Produces<ScreenRuntimeStatus>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Returns the live operational snapshot polled by the Kiosk UI to detect offline mode and package version bumps.
        /// </summary>
        /// <param name="httpContext">HTTP context used to disable caching on status polls.</param>
        /// <param name="options">Configured Screen Server options.</param>
        /// <param name="identityStore">Screen Manager identity store.</param>
        /// <param name="connectivityState">Live Highscore Hub connectivity state.</param>
        /// <param name="packageStore">Local package store.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>The current <see cref="ScreenRuntimeStatus"/>.</returns>
        private static async Task<IResult> HandleGetStatusAsync(
                HttpContext httpContext,
                IOptions<ScreenServerOptions> options,
                IScreenIdentityStore identityStore,
                IHubConnectivityState connectivityState,
                ILocalPackageStore packageStore,
                CancellationToken cancellationToken)
        {
                // Prevent browser caching so the Kiosk UI immediately sees package version bumps and Hub failover changes.
                httpContext.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";

                ScreenManagerIdentity? identity = await identityStore.LoadAsync(cancellationToken: cancellationToken);

                // CanAcceptChanges mirrors IsGuestActive negation so callers know whether a non-forced update will activate immediately.
                ScreenRuntimeStatus status = new(
                        NodeId: options.Value.NodeId,
                        ScreenId: identity?.ScreenId,
                        RegistrationStatus: identity?.RegistrationStatus ?? "Unenrolled",
                        IsHubOffline: connectivityState.IsOffline,
                        LastHubFailureUtc: connectivityState.LastFailureUtc,
                        ActiveBundleChecksum: packageStore.CurrentPackage?.Package.BundleChecksum,
                        PackageVersion: packageStore.ActivePackageVersion,
                        HasPendingActivation: packageStore.HasPendingActivation,
                        CanAcceptChanges: !packageStore.IsGuestActive);

                return Results.Ok(value: status);
        }
}


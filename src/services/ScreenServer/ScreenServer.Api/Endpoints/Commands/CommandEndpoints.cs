namespace ScreenServer.Api.Endpoints.Commands;

using Microsoft.AspNetCore.Mvc;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Maps Kiosk UI host-command and guest-session readiness endpoints.
/// </summary>
public static class CommandEndpoints
{
        /// <summary>
        /// Registers <c>POST /api/screen/commands/dispatch</c> and <c>POST /api/screen/session/state</c>.
        /// </summary>
        /// <param name="app">The endpoint route builder.</param>
        public static void MapCommandEndpoints(this IEndpointRouteBuilder app)
        {
                ArgumentNullException.ThrowIfNull(argument: app);

                app.MapPost(
                        pattern: "/api/screen/commands/dispatch",
                        handler: HandleDispatchAsync)
                        .WithName(endpointName: "DispatchKioskHostCommand")
                        .Produces<HostCommandResponse>(statusCode: StatusCodes.Status200OK);

                app.MapPost(
                        pattern: "/api/screen/session/state",
                        handler: HandleSetGuestStateAsync)
                        .WithName(endpointName: "UpdateGuestSessionState")
                        .Produces(statusCode: StatusCodes.Status204NoContent);
        }

        /// <summary>
        /// Routes a Kiosk UI <c>JsonUiHostCommand</c> (such as <c>SubmitScore</c> or <c>FetchLeaderboard</c>) through <see cref="IKioskCommandRouter"/>.
        /// </summary>
        /// <param name="request">Command name and payload from the Kiosk UI.</param>
        /// <param name="commandRouter">Host command router.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>The resolved state updates and data sources for <c>JsonUiRenderer</c>.</returns>
        private static async Task<IResult> HandleDispatchAsync(
                [FromBody] HostCommandRequest request,
                IKioskCommandRouter commandRouter,
                CancellationToken cancellationToken)
        {
                HostCommandResponse response = await commandRouter.ExecuteAsync(
                        request: request,
                        cancellationToken: cancellationToken);
                return Results.Ok(value: response);
        }

        /// <summary>
        /// Updates whether a visitor is actively interacting with the kiosk so non-forced UI pushes can defer safely.
        /// </summary>
        /// <param name="request">Guest session state flag.</param>
        /// <param name="packageStore">Local package store managing deferred activation.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>204 No Content</c> once updated (and any pending bundle activated if idle).</returns>
        private static async Task<IResult> HandleSetGuestStateAsync(
                [FromBody] GuestSessionStateRequest request,
                ILocalPackageStore packageStore,
                CancellationToken cancellationToken)
        {
                await packageStore.SetGuestActiveAsync(
                        isGuestActive: request.IsGuestActive,
                        cancellationToken: cancellationToken);
                return Results.NoContent();
        }
}


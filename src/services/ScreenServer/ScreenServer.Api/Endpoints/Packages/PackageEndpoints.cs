namespace ScreenServer.Api.Endpoints.Packages;

using Microsoft.AspNetCore.Mvc;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;
using ScreenServer.Domain.Exceptions;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Maps endpoints for reading the active UI package and deploying atomic package updates.
/// </summary>
public static class PackageEndpoints
{
        /// <summary>
        /// Registers active-package query and atomic deployment endpoints.
        /// </summary>
        /// <param name="app">The endpoint route builder.</param>
        public static void MapPackageEndpoints(this IEndpointRouteBuilder app)
        {
                ArgumentNullException.ThrowIfNull(argument: app);

                app.MapGet(
                        pattern: "/api/screen/package/active",
                        handler: HandleGetActivePackage)
                        .WithName(endpointName: "GetActiveUiPackage")
                        .Produces<ActivePackageSnapshot>(statusCode: StatusCodes.Status200OK)
                        .Produces(statusCode: StatusCodes.Status404NotFound);

                app.MapPost(
                        pattern: "/api/screen/package/deploy",
                        handler: HandleDeployPackageAsync)
                        .WithName(endpointName: "DeployUiPackage")
                        .Produces<DeployPackageResult>(statusCode: StatusCodes.Status200OK)
                        .ProducesProblem(statusCode: StatusCodes.Status400BadRequest);

                app.MapPost(
                        pattern: "/api/screen/package/deploy-direct",
                        handler: HandleDirectPush)
                        .WithName(endpointName: "DeployUiPackageDirect")
                        .Produces(statusCode: StatusCodes.Status202Accepted);
        }

        /// <summary>
        /// Returns the currently active UI package snapshot with locally rewritten asset URLs.
        /// </summary>
        /// <param name="httpContext">Current HTTP context used to disable browser caching.</param>
        /// <param name="packageStore">Local package store.</param>
        /// <returns>The active snapshot, or <c>404 Not Found</c> if no package is loaded yet.</returns>
        private static IResult HandleGetActivePackage(
                HttpContext httpContext,
                ILocalPackageStore packageStore)
        {
                // Disable Chromium caching so atomic package swaps take effect immediately on reload.
                httpContext.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";

                ActivePackageSnapshot? current = packageStore.CurrentPackage;
                return current is null ? Results.NotFound() : Results.Ok(value: current);
        }

        /// <summary>
        /// Synchronously verifies, stages, and deploys (or defers if a guest is active) an incoming UI bundle.
        /// </summary>
        /// <param name="package">Raw checksum-sealed UI bundle.</param>
        /// <param name="force">
        /// Optional query flag (<c>?force=true</c>). Defaults to <see langword="false"/> so callers omitting the query
        /// parameter do not receive a <c>400 Bad Request</c> from ASP.NET Core Minimal API parameter binding.
        /// Set to <see langword="true"/> to interrupt an active guest and activate immediately.
        /// </param>
        /// <param name="packageStore">Local package store.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>Deployment result summary, or <c>400 Bad Request</c> ProblemDetails if integrity fails.</returns>
        private static async Task<IResult> HandleDeployPackageAsync(
                [FromBody] ScreenBundlePackage package,
                ILocalPackageStore packageStore,
                CancellationToken cancellationToken,
                [FromQuery] bool force = false)
        {
                try
                {
                        DeployPackageResult result = await packageStore.DeployAsync(
                                package: package,
                                force: force,
                                cancellationToken: cancellationToken);
                        return Results.Ok(value: result);
                }
                catch (PackageIntegrityException ex)
                {
                        return Results.Problem(
                                title: "Package integrity verification failed.",
                                detail: ex.Message,
                                statusCode: StatusCodes.Status400BadRequest);
                }
        }

        /// <summary>
        /// Accepts a direct push from Screen Manager, immediately returns <c>202 Accepted</c>, and delegates
        /// execution + acknowledgement to <see cref="IScreenCommandProcessor"/> in the background.
        /// </summary>
        /// <param name="httpContext">HTTP context carrying optional <c>X-Command-Id</c> for idempotency.</param>
        /// <param name="package">Raw checksum-sealed UI bundle.</param>
        /// <param name="identityStore">Identity store providing the enrolled ScreenId for acknowledgement.</param>
        /// <param name="commandProcessor">Command processor handling deduplication and Screen Manager ack.</param>
        /// <param name="force">
        /// Optional query flag (<c>?force=true</c>). Defaults to <see langword="false"/> so normal direct pushes without a
        /// query string succeed instead of failing Minimal API binding with <c>400 Bad Request</c>.
        /// Set to <see langword="true"/> to activate immediately even during an active guest session.
        /// </param>
        /// <returns><c>202 Accepted</c>.</returns>
        private static IResult HandleDirectPush(
                HttpContext httpContext,
                [FromBody] ScreenBundlePackage package,
                IScreenIdentityStore identityStore,
                IScreenCommandProcessor commandProcessor,
                [FromQuery] bool force = false)
        {
                // Preserve ScreenManagerService's X-Command-Id so ScreenCommandProcessor deduplicates if the same command is also polled via heartbeat.
                Guid commandId = Guid.TryParse(
                        input: httpContext.Request.Headers["X-Command-Id"].FirstOrDefault(),
                        result: out Guid parsedId)
                        ? parsedId
                        : Guid.CreateVersion7();

                // Return 202 immediately so ScreenManagerService's 5s direct-forward timeout never triggers a duplicate enqueue.
                _ = Task.Run(function: async () =>
                {
                        // Use CancellationToken.None because the HTTP request finishes right after returning 202.
                        ScreenManagerIdentity? identity = await identityStore.LoadAsync(cancellationToken: CancellationToken.None);

                        if (identity is null)
                        {
                                return;
                        }

                        // Wrap the pushed package as a synthetic UpdateUi command so staging, error handling, and ack reuse one code path.
                        string payloadJson = System.Text.Json.JsonSerializer.Serialize(value: package);
                        ScreenCommandResponse command = new(
                                CommandId: commandId,
                                ScreenId: identity.ScreenId,
                                CommandType: ScreenServerConstants.COMMAND_UPDATE_UI,
                                HttpMethod: HttpMethod.Post.Method,
                                TargetPath: "/api/screen/package/deploy-direct",
                                PayloadJson: payloadJson,
                                HeadersJson: null,
                                Status: "Dispatched",
                                ResultMessage: null,
                                CreatedAtUtc: DateTimeOffset.UtcNow,
                                ExpiresAtUtc: DateTimeOffset.UtcNow.AddMinutes(minutes: 5),
                                DispatchedAtUtc: DateTimeOffset.UtcNow,
                                AcknowledgedAtUtc: null,
                                IsForced: force);

                        await commandProcessor.ExecuteAndAcknowledgeAsync(
                                screenId: identity.ScreenId,
                                command: command,
                                cancellationToken: CancellationToken.None);
                });

                return Results.Accepted();
        }
}


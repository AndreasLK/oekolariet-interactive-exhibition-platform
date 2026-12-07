using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Commands;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/{id}/forward</c>, dispatching an administrative request to a screen
/// either synchronously over HTTP or asynchronously via the screen command queue.
/// </summary>
/// <remarks>
/// Non-standard HTTP dispatch semantics: Dynamically returns either <c>200 OK</c> (when <c>DeliveredVia == "Direct"</c>
/// and the upstream screen responded synchronously) or <c>202 Accepted</c> with a <c>Location</c> header pointing to
/// <c>/api/v1/screens/{id}/commands/{commandId}</c> (when queued for heartbeat delivery), while returning
/// <c>409 Conflict</c> if the screen reports <c>CanAcceptChanges == false</c> and <c>Force</c> is not set.
/// <para>What we gain (Pros): Callers (such as ContentService publishing or the Admin UI) use a single unified endpoint and immediately know from the HTTP status code whether execution finished inline or requires polling. What we lose (Cons): SDK callers and OpenAPI clients must handle two distinct 2xx success status codes (<c>200</c> vs <c>202</c>) from the same POST route.</para>
/// </remarks>
public static class ForwardScreenRequestEndpoint
{
        /// <summary>
        /// <see cref="ForwardResultDto.DeliveredVia"/> value indicating the request was delivered synchronously to the screen's reachable URL.
        /// </summary>
        private const string DELIVERED_DIRECT = "Direct";

        /// <summary>
        /// Command type permitted for non-admin callers authorized under <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.
        /// </summary>
        private const string PUBLISH_COMMAND_TYPE = "UpdateUi";

        /// <summary>
        /// Target path permitted for non-admin callers authorized under <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.
        /// </summary>
        private const string PUBLISH_TARGET_PATH = "/api/ui";

        /// <summary>
        /// HTTP method permitted for non-admin callers authorized under <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.
        /// </summary>
        private const string PUBLISH_HTTP_METHOD = "POST";

        /// <summary>
        /// Maps the direct/queued request forwarding endpoint onto <paramref name="group"/> under
        /// <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/> (with non-admin callers restricted to UI updates).
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> configured with authorization and OpenAPI response schemas.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Require Publish or Admin JWT auth; document 200 (direct), 202 (queued), and 409 (screen busy) outcomes.
                return group.MapPost(pattern: "/{id:guid}/forward", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthPolicies.POLICY_PUBLISH)
                        .Produces<ForwardScreenResponse>(statusCode: StatusCodes.Status200OK)
                        .Produces<ForwardScreenResponse>(statusCode: StatusCodes.Status202Accepted)
                        .ProducesProblem(statusCode: StatusCodes.Status403Forbidden)
                        .ProducesProblem(statusCode: StatusCodes.Status409Conflict);
        }

        /// <summary>
        /// Dispatches the forwarding request to the application layer and translates the delivery outcome into
        /// <c>200 OK</c> or <c>202 Accepted</c>.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="request">Command payload, target path, delivery mode, TTL, force flag, and optional asset allowlist.</param>
        /// <param name="handler">Command handler executing direct HTTP relay and/or command-queue persistence.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>
        /// <c>200 OK</c> with upstream response details when delivered directly; otherwise <c>202 Accepted</c> with a
        /// status polling URI in the <c>Location</c> header.
        /// </returns>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when <paramref name="id"/> does not exist (mapped to <c>404 Not Found</c>).</exception>
        /// <exception cref="Domain.Exceptions.ScreenNotApprovedException">Thrown when the target screen is not approved (mapped to <c>403 Forbidden</c>).</exception>
        /// <exception cref="Domain.Exceptions.ScreenBusyException">Thrown when the screen cannot accept changes and <c>Force</c> is false (mapped to <c>409 Conflict</c>).</exception>
        /// <exception cref="Domain.Exceptions.DirectForwardFailedException">Thrown when direct delivery fails in <c>DirectOnly</c> mode (mapped to <c>502 Bad Gateway</c>).</exception>
        /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when <c>DeliveryMode</c> or command fields are invalid (mapped to <c>400 Bad Request</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                ForwardScreenRequest request,
                IDispatchScreenRequestCommandHandler handler,
                HttpContext httpContext,
                CancellationToken cancellationToken)
        {
                // Non-admin callers with PublishGame may only push standard UpdateUi packages, never arbitrary commands or headers.
                if (IsRestrictedPublisherViolation(httpContext: httpContext, request: request))
                {
                        return Results.Forbid();
                }

                DispatchScreenRequest command = ScreenForwardingMapper.ToCommand(screenId: id, request: request);
                ForwardResultDto result = await handler.HandleAsync(command: command, cancellationToken: cancellationToken);
                ForwardScreenResponse response = ScreenForwardingMapper.ToForwardResponse(dto: result);

                // Return 200 OK for synchronous direct delivery, or 202 Accepted with the status-polling Location
                // pointing to GetScreenCommandStatusEndpoint (exposed to Blazor WASM via BlazorCorsOptionsSetup).
                return result.DeliveredVia == DELIVERED_DIRECT
                        ? Results.Ok(value: response)
                        : Results.Accepted(uri: $"{httpContext.Request.PathBase}/api/v1/screens/{id}/commands/{result.CommandId}", value: response);
        }

        /// <summary>
        /// Determines whether an authenticated non-admin publisher is attempting a forward operation outside the
        /// safe <c>UpdateUi</c> publish scope.
        /// </summary>
        /// <param name="httpContext">Current HTTP context containing the authenticated principal.</param>
        /// <param name="request">Incoming screen forward request.</param>
        /// <returns><see langword="true"/> if the request must be forbidden; otherwise, <see langword="false"/>.</returns>
        private static bool IsRestrictedPublisherViolation(HttpContext httpContext, ForwardScreenRequest request)
        {
                // Anonymous test mode (AllowAnonymousAdminAccess) and full admins are permitted unrestricted forwarding.
                if (httpContext.User.Identity?.IsAuthenticated != true
                        || ScreenAuthPolicies.IsAdmin(user: httpContext.User))
                {
                        return false;
                }

                // Publishers may only POST non-forced UpdateUi payloads to /api/ui without injecting custom HTTP headers.
                bool isValidPublishTarget =
                        string.Equals(a: request.CommandType, b: PUBLISH_COMMAND_TYPE, comparisonType: StringComparison.Ordinal)
                        && string.Equals(a: request.TargetPath, b: PUBLISH_TARGET_PATH, comparisonType: StringComparison.Ordinal)
                        && string.Equals(a: request.Method, b: PUBLISH_HTTP_METHOD, comparisonType: StringComparison.OrdinalIgnoreCase)
                        && !request.Force
                        && (request.Headers is null || request.Headers.Count == 0);

                return !isValidPublishTarget;
        }
}


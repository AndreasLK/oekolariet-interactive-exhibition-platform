using System.Security.Claims;
using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Common;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using FacadeRequests = ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Heartbeat;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/{id}/heartbeat</c>, recording screen presence, readiness, and
/// network telemetry while returning any queued commands awaiting pickup.
/// </summary>
public static class RecordScreenHeartbeatEndpoint
{
        /// <summary>
        /// Maps the screen-authenticated heartbeat endpoint onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> for further metadata configuration.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Restrict heartbeats to ScreenToken auth so only the screen itself can update its presence and drain queued commands.
                return group.MapPost(pattern: "/{id:guid}/heartbeat", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_SCREEN_ONLY)
                        .Produces<ScreenHeartbeatResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Enforces token-to-route ownership, captures the resolved remote IP, records the heartbeat, and returns
        /// pending queued commands in <c>200 OK</c>.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="request">Telemetry, readiness, hardware specs, and optional command acknowledgments from the screen.</param>
        /// <param name="httpContext">Current HTTP context used to extract the forwarded/socket public IP.</param>
        /// <param name="user">Authenticated screen principal carrying <see cref="ClaimTypes.NameIdentifier"/>.</param>
        /// <param name="handler">Command handler persisting heartbeat state and fetching pending commands.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>
        /// <c>403 Forbidden</c> if the bearer token does not belong to <paramref name="id"/>; otherwise <c>200 OK</c>
        /// with a <see cref="ScreenHeartbeatResponse"/>.
        /// </returns>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when the screen record no longer exists (mapped to <c>404 Not Found</c>).</exception>
        /// <exception cref="Domain.Exceptions.ScreenNotApprovedException">Thrown when the screen is not approved (mapped to <c>403 Forbidden</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                RecordScreenHeartbeatRequest request,
                HttpContext httpContext,
                ClaimsPrincipal user,
                IRecordScreenHeartbeatCommandHandler handler,
                CancellationToken cancellationToken)
        {
                // Prevent a valid screen token for Screen A from forging heartbeats or draining commands for Screen B.
                // Return 403 Forbid (not 401) because the token itself is valid for a different screen.
                string? claimId = user.FindFirstValue(claimType: ClaimTypes.NameIdentifier);
                if (!Guid.TryParse(input: claimId, result: out Guid authenticatedScreenId) || authenticatedScreenId != id)
                {
                        return Results.Forbid();
                }

                // Resolve the public/proxy client IP server-side rather than trusting client-reported public IP fields
                // so NATed or misconfigured kiosks cannot spoof their observed public endpoint.
                string? publicIp = ClientIpResolver.ResolveRemoteIp(httpContext: httpContext);
                FacadeRequests.RecordScreenHeartbeatRequest command = ScreenHeartbeatMapper.ToCommand(
                        screenId: id,
                        publicIpAddress: publicIp,
                        request: request);

                ScreenHeartbeatResultDto result = await handler.HandleAsync(command: command, cancellationToken: cancellationToken);
                return Results.Ok(value: ScreenHeartbeatMapper.ToResponse(dto: result));
        }
}


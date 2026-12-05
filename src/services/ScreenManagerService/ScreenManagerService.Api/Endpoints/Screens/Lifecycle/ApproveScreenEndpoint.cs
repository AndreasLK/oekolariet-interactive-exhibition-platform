using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/{id}/approve</c>, transitioning an enrolled screen to
/// <c>Approved</c> so its <c>scr_</c> bearer token is accepted by screen-facing endpoints.
/// </summary>
public static class ApproveScreenEndpoint
{
        /// <summary>
        /// Maps the administrator-only screen approval endpoint onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthSetup.POLICY_ADMIN"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
#warning TEMPORARY STAGING BYPASS: Remove Auth:AllowAnonymousScreenApproval before production release!
                // TODO: SECURITY — TEMPORARY STAGING BYPASS! Remove AllowAnonymousScreenApproval once AuthService is running on staging.
                IConfiguration? configuration = ((IEndpointRouteBuilder)group).ServiceProvider.GetService<IConfiguration>();
                bool allowAnonymousApproval = configuration?.GetValue<bool>("Auth:AllowAnonymousScreenApproval") == true;

                RouteHandlerBuilder endpoint = group.MapPost(pattern: "/{id:guid}/approve", handler: HandleAsync)
                        .Produces<ScreenResponse>(statusCode: StatusCodes.Status200OK);

                // Only administrators may promote a Pending or Revoked screen to Approved unless staging bypass is enabled.
                if (allowAnonymousApproval)
                {
                        return endpoint.AllowAnonymous();
                }

                return endpoint.RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_ADMIN);
        }

        /// <summary>
        /// Approves screen <paramref name="id"/> and returns the updated screen representation.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="handler">Command handler performing the approval state transition.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> containing the approved <see cref="ScreenResponse"/>.</returns>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when <paramref name="id"/> does not exist (mapped to <c>404 Not Found</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                IApproveScreenCommandHandler handler,
                CancellationToken cancellationToken)
        {
                // Approving transitions the DB status so the screen's initial scr_ token starts authenticating on the very next request.
                ScreenDto result = await handler.HandleAsync(
                        command: new ApproveScreenRequest(ScreenId: id),
                        cancellationToken: cancellationToken);

                return Results.Ok(value: ScreenRegistrationMapper.ToScreenResponse(dto: result));
        }
}


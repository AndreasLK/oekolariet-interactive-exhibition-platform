using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.Queries;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>GET /api/v1/screens</c>, returning a paginated, filterable list of registered screens.
/// </summary>
public static class ListScreensEndpoint
{
        /// <summary>
        /// Maps the paginated screen listing endpoint onto <paramref name="group"/> under
        /// <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> requiring <see cref="ScreenAuthPolicies.POLICY_PUBLISH"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Expose paginated screen inventory queries at the group root (/api/v1/screens) for publishers and admins.
                return group.MapGet(pattern: "/", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthPolicies.POLICY_PUBLISH)
                        .Produces<PagedScreensResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Queries screens filtered by optional registration status, computed presence status, and free-text search.
        /// </summary>
        /// <param name="queries">Read-side screen query service.</param>
        /// <param name="registrationStatus">Optional filter (<c>Pending</c>, <c>Approved</c>, or <c>Revoked</c>).</param>
        /// <param name="presenceStatus">Optional filter (<c>Online</c>, <c>Offline</c>, or <c>Unknown</c>).</param>
        /// <param name="search">Optional substring matched against node ID, name, location, or MAC address.</param>
        /// <param name="page">1-based page number (defaults to <c>1</c>).</param>
        /// <param name="pageSize">Maximum items per page (defaults to <c>50</c>).</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> containing a <see cref="PagedScreensResponse"/>.</returns>
        private static async Task<IResult> HandleAsync(
                IScreenQueries queries,
                string? registrationStatus = null,
                string? presenceStatus = null,
                string? search = null,
                int page = 1,
                int pageSize = 50,
                CancellationToken cancellationToken = default)
        {
                // Accept string? status filters (normalized/validated in IScreenQueries) rather than enum bindings so invalid
                // query values flow through DomainValidationException -> GlobalExceptionHandler instead of bare binding errors.
                // Delegate pagination clamping and status filtering to IScreenQueries so API layer stays thin.
                PagedDto<ScreenDto> result = await queries.ListScreensAsync(
                        registrationStatus: registrationStatus,
                        presenceStatus: presenceStatus,
                        search: search,
                        page: page,
                        pageSize: pageSize,
                        cancellationToken: cancellationToken);

                return Results.Ok(value: ScreenRegistrationMapper.ToPagedResponse(dto: result));
        }
}


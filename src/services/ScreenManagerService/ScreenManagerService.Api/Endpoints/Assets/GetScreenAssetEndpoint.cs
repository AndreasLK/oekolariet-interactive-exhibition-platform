using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Application.Interfaces.QueryHandlers;
using ScreenManagerService.Application.Models;

namespace ScreenManagerService.Api.Endpoints.Assets;

/// <summary>
/// Endpoint handler for <c>GET /api/v1/screens/{id}/assets/{imageId}</c>, streaming allowlisted
/// <c>ContentService</c> images through <c>ScreenManagerService</c> to authenticated screens.
/// </summary>
/// <remarks>
/// Non-standard asset proxy pattern: Proxies <c>ContentService</c> image streams through <c>ScreenManagerService</c>
/// gated by a per-screen allowlist and <see cref="ScreenAuthSetup.POLICY_SCREEN_ONLY"/> claim binding rather than
/// issuing direct <c>ContentService</c> URLs or screen credentials.
/// <para>What we gain (Pros): Screens only ever hold one credential (<c>scr_</c> token) and cannot enumerate or fetch unapproved <c>ContentService</c> images outside their assigned exhibition payload. What we lose (Cons): Image bytes transit an extra network hop through <c>ScreenManagerService</c>, and range requests are disabled.</para>
/// </remarks>
public static class GetScreenAssetEndpoint
{
        /// <summary>
        /// Registers the <c>GET /{id:guid}/assets/{imageId:guid}</c> route on <paramref name="group"/>, protected by
        /// <see cref="ScreenAuthSetup.POLICY_SCREEN_ONLY"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        public static void Map(RouteGroupBuilder group)
        {
                // Require ScreenToken authentication and document 200 stream + 403/404 ProblemDetails outcomes for OpenAPI.
                group.MapGet(pattern: "/{id:guid}/assets/{imageId:guid}", handler: HandleAsync)
                        .RequireAuthorization(policyNames: ScreenAuthSetup.POLICY_SCREEN_ONLY)
                        .WithName(endpointName: "GetScreenAsset")
                        .Produces(statusCode: StatusCodes.Status200OK)
                        .Produces<ProblemDetails>(statusCode: StatusCodes.Status403Forbidden)
                        .Produces<ProblemDetails>(statusCode: StatusCodes.Status404NotFound);
        }

        /// <summary>
        /// Verifies that the authenticated screen owns route <paramref name="id"/>, validates allowlist access via
        /// <paramref name="handler"/>, and streams the upstream image bytes directly to the HTTP response.
        /// </summary>
        /// <param name="id">Target screen identifier from the route.</param>
        /// <param name="imageId">ContentService image identifier requested by the screen.</param>
        /// <param name="user">Authenticated screen principal carrying <see cref="ClaimTypes.NameIdentifier"/>.</param>
        /// <param name="httpContext">Current HTTP context used to tie upstream stream disposal to response completion.</param>
        /// <param name="handler">Query handler verifying the screen's asset allowlist and opening the upstream stream.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>
        /// <c>403 Forbidden</c> when the token's <c>NameIdentifier</c> does not match <paramref name="id"/>; otherwise
        /// <c>200 OK</c> streaming the upstream image payload.
        /// </returns>
        /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when <paramref name="imageId"/> is empty (mapped to <c>400 Bad Request</c>).</exception>
        /// <exception cref="Domain.Exceptions.ScreenNotFoundException">Thrown when the screen or upstream asset is not found (mapped to <c>404 Not Found</c>).</exception>
        /// <exception cref="Domain.Exceptions.ScreenNotApprovedException">Thrown when the screen is not approved (mapped to <c>403 Forbidden</c>).</exception>
        /// <exception cref="Domain.Exceptions.ScreenAssetNotAllowedException">Thrown when <paramref name="imageId"/> is not in the screen's allowlist (mapped to <c>403 Forbidden</c>).</exception>
        private static async Task<IResult> HandleAsync(
                Guid id,
                Guid imageId,
                ClaimsPrincipal user,
                HttpContext httpContext,
                IStreamScreenAssetQueryHandler handler,
                CancellationToken cancellationToken)
        {
                // Enforce claim-to-route binding so a compromised screen token cannot probe another screen's allowlist.
                // Return 403 Forbid (not 401) because the caller already presented a valid ScreenToken for a different screen.
                string? claimedId = user.FindFirstValue(claimType: ClaimTypes.NameIdentifier);
                if (!Guid.TryParse(input: claimedId, result: out Guid parsedScreenId) || parsedScreenId != id)
                {
                        return Results.Forbid();
                }

                // Delegate allowlist enforcement and ContentService HTTP streaming to the application query handler.
                ProxiedImageStream asset = await handler.HandleAsync(
                        screenId: id,
                        imageId: imageId,
                        cancellationToken: cancellationToken);

                // Keep the upstream HttpResponseMessage alive until ASP.NET Core finishes streaming bytes to the screen;
                // a local `using` block here would dispose the stream before Results.Stream begins writing the response body.
                httpContext.Response.RegisterForDisposeAsync(disposable: asset);

                // Disable range processing because upstream ContentService streams are forwarded sequentially without buffering.
                return Results.Stream(
                        stream: asset.Content,
                        contentType: asset.ContentType,
                        fileDownloadName: null,
                        lastModified: null,
                        entityTag: null,
                        enableRangeProcessing: false);
        }
}


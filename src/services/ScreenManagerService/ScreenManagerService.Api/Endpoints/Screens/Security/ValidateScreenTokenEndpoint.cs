using ScreenManagerService.Api.Common;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using FacadeRequests = ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/auth/validate</c>, allowing internal sibling services to verify
/// an opaque <c>scr_</c> bearer token without direct database access.
/// </summary>
/// <remarks>
/// Non-standard internal authentication boundary: Uses <c>.AllowAnonymous()</c> combined with
/// <see cref="InternalApiKeyFilter"/> (<c>X-Internal-Api-Key</c>) instead of JWT bearer authorization, and always
/// returns <c>200 OK</c> with <see cref="ValidateScreenTokenResponse.IsValid"/> indicating token validity.
/// <para>What we gain (Pros): Internal services (such as GameHost or ContentService) can introspect opaque screen tokens with a lightweight shared key and inspect structured validity/status fields without parsing 401 failures. What we lose (Cons): Relies on shared-secret security rather than mTLS/OIDC client credentials, and callers must check <c>IsValid</c> in the <c>200 OK</c> payload rather than relying on HTTP status codes.</para>
/// </remarks>
public static class ValidateScreenTokenEndpoint
{
        /// <summary>
        /// Maps the internal token-introspection endpoint onto <paramref name="group"/>, guarded by
        /// <see cref="InternalApiKeyFilter"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> configured with anonymous bearer access and internal API-key filtering.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Bypass JWT/ScreenToken auth because the caller is an internal microservice authenticated via X-Internal-Api-Key;
                // this separates caller auth failures (401/403 from the filter) from inspected screen-token invalidity (200 IsValid=false).
                return group.MapPost(pattern: "/auth/validate", handler: HandleAsync)
                        .AllowAnonymous()
                        .AddEndpointFilter<InternalApiKeyFilter>()
                        .Produces<ValidateScreenTokenResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Validates the supplied opaque screen token and returns its validity and registration status.
        /// </summary>
        /// <param name="request">Payload containing the raw <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> token to inspect.</param>
        /// <param name="handler">Command handler verifying token format, approval status, and secret hash.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns><c>200 OK</c> with <see cref="ValidateScreenTokenResponse"/> (<c>IsValid</c> true/false).</returns>
        private static async Task<IResult> HandleAsync(
                ValidateScreenTokenRequest request,
                IValidateScreenTokenCommandHandler handler,
                CancellationToken cancellationToken)
        {
                ScreenTokenValidationDto result = await handler.HandleAsync(
                        command: new FacadeRequests.ValidateScreenTokenRequest(Token: request.Token),
                        cancellationToken: cancellationToken);

                return Results.Ok(value: ScreenRegistrationMapper.ToValidateTokenResponse(dto: result));
        }
}


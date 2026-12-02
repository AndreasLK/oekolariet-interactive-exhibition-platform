using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Mapper;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using FacadeRequests = ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Api.Endpoints.Screens;

/// <summary>
/// Endpoint handler for <c>POST /api/v1/screens/enroll</c>, allowing kiosk screens to self-register anonymously
/// into <c>Pending</c> status under per-IP rate limiting.
/// </summary>
/// <remarks>
/// Non-standard enrollment semantics: Combines anonymous per-IP rate-limited self-enrollment with idempotent
/// re-enrollment on the same <c>POST</c> route, returning <c>201 Created</c> with a one-time plaintext secret only
/// on initial creation and <c>200 OK</c> without re-exposing the secret on subsequent calls.
/// <para>What we gain (Pros): Unattended exhibition kiosks can boot and register themselves automatically without pre-provisioned admin credentials, while repeated boot retries cannot leak an existing screen's secret. What we lose (Cons): Unauthenticated callers can create <c>Pending</c> records up to the rate limit (<c>15/min</c> per IP), requiring explicit admin approval before the screen becomes active.</para>
/// </remarks>
public static class EnrollScreenEndpoint
{
        /// <summary>
        /// Maps the anonymous, rate-limited screen enrollment endpoint onto <paramref name="group"/>.
        /// </summary>
        /// <param name="group">The versioned <c>/api/v1/screens</c> route group.</param>
        /// <returns>A <see cref="RouteHandlerBuilder"/> configured with <see cref="ScreenAuthSetup.ENROLL_RATE_LIMIT_POLICY"/>.</returns>
        public static RouteHandlerBuilder Map(RouteGroupBuilder group)
        {
                // Allow anonymous kiosk boot-up registration while shedding floods via per-IP fixed-window rate limiting (429).
                return group.MapPost(pattern: "/enroll", handler: HandleAsync)
                        .AllowAnonymous()
                        .RequireRateLimiting(policyName: ScreenAuthSetup.ENROLL_RATE_LIMIT_POLICY)
                        .Produces<EnrollScreenResponse>(statusCode: StatusCodes.Status201Created)
                        .Produces<EnrollScreenResponse>(statusCode: StatusCodes.Status200OK);
        }

        /// <summary>
        /// Registers a new pending screen or idempotently refreshes an existing enrollment by <c>NodeId</c>/<c>MacAddress</c>.
        /// </summary>
        /// <param name="request">Screen hardware identity, network hints, and display specifications.</param>
        /// <param name="handler">Command handler executing idempotent enrollment and one-time secret generation.</param>
        /// <param name="cancellationToken">Request cancellation token.</param>
        /// <returns>
        /// <c>201 Created</c> with <c>Location: /api/v1/screens/{ScreenId}</c> and the one-time secret when newly
        /// created; otherwise <c>200 OK</c> for an existing registration without re-issuing the secret.
        /// </returns>
        /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when required identity fields, MAC address format, or hardware specs fail validation (mapped to <c>400 Bad Request</c>).</exception>
        private static async Task<IResult> HandleAsync(
                EnrollScreenRequest request,
                IEnrollScreenCommandHandler handler,
                HttpContext httpContext,
                CancellationToken cancellationToken)
        {
                FacadeRequests.EnrollScreenRequest command = ScreenRegistrationMapper.ToCommand(request: request);
                ScreenEnrollmentOutcomeDto result = await handler.HandleAsync(command: command, cancellationToken: cancellationToken);
                EnrollScreenResponse response = ScreenRegistrationMapper.ToEnrollResponse(dto: result);

                // Distinguish first-time creation (201 + Location + one-time secret) from idempotent re-enrollment (200).
                // Secret is omitted on 200 OK because only its one-way hash is stored and re-exposing it on an anonymous route
                // would allow anyone knowing a NodeId/MacAddress to hijack an already-enrolled screen.
                return result.IsNewRegistration
                        ? Results.Created(uri: $"{httpContext.Request.PathBase}/api/v1/screens/{result.ScreenId}", value: response)
                        : Results.Ok(value: response);
        }
}


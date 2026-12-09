using EditorService.Application.Exceptions;
using EditorService.Domain.Exceptions;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EditorService.Api.ExceptionHandling
{
        /// <summary>
        /// Turns known exceptions into HTTP status codes with a ProblemDetails body.
        /// Unknown exceptions are left to ASP.NET Core, which returns a generic 500.
        /// </summary>
        public sealed class GlobalExceptionHandler : IExceptionHandler
        {
                private const string CORS_POLICY_NAME = "EditorUi";

                private readonly IProblemDetailsService _problemDetails;
                private readonly ICorsService _corsService;
                private readonly ICorsPolicyProvider _corsPolicyProvider;

                /// <summary>
                /// Initializes a new instance of the <see cref="GlobalExceptionHandler"/> class.
                /// </summary>
                /// <param name="problemDetails">Writes the ProblemDetails response.</param>
                /// <param name="corsService">Evaluates and applies CORS headers on error responses.</param>
                /// <param name="corsPolicyProvider">Resolves the configured CORS policy.</param>
                public GlobalExceptionHandler(
                        IProblemDetailsService problemDetails,
                        ICorsService corsService,
                        ICorsPolicyProvider corsPolicyProvider)
                {
                        this._problemDetails = problemDetails;
                        this._corsService = corsService;
                        this._corsPolicyProvider = corsPolicyProvider;
                }

                /// <summary>
                /// Maps the exception to a status code and writes the response.
                /// </summary>
                /// <param name="httpContext">The current request.</param>
                /// <param name="exception">The exception that was thrown.</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns><see langword="true"/> if the exception was handled; otherwise <see langword="false"/>.</returns>
                public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
                {
                        // ExceptionHandlerMiddleware clears response headers before calling IExceptionHandler,
                        // so re-apply CORS headers so browser clients can read ProblemDetails errors.
                        await this.ApplyCorsHeadersAsync(httpContext: httpContext);

                        // Specific exceptions first. DomainException last, because all the others are also DomainExceptions.
                        (int statusCode, string title) = exception switch
                        {
                                GameLockedException => (StatusCodes.Status423Locked, "Spillet er låst"),
                                EditLockRequiredException => (StatusCodes.Status409Conflict, "Du har ikke låsen"),
                                ConcurrencyConflictException => (StatusCodes.Status409Conflict, "Spillet er ændret af en anden"),
                                DomainValidationException => (StatusCodes.Status400BadRequest, "Valideringsfejl"),
                                DomainException => (StatusCodes.Status400BadRequest, "Forretningsregel overtrådt"),
                                GameNotFoundException => (StatusCodes.Status404NotFound, "Spillet findes ikke"),
                                ScreensUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Skærmene kan ikke hentes lige nu"),
                                HighscoresUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Highscore-listen kan ikke nås lige nu. Prøv igen om lidt"),
                                _ => (0, string.Empty) // Any other exception: mark it as unknown with status code 0.
                        };

                        // Unknown exceptions are not handled here. ASP.NET Core returns a generic 500
                        // without details, so internal information is never shown to the user (OWASP).
                        if (statusCode == 0)
                        {
                                return false;
                        }

                        // Set the HTTP status code on the response, e.g. 423 when the game is locked.
                        httpContext.Response.StatusCode = statusCode;

                        // Write the error as ProblemDetails JSON, the standard format for API errors (RFC 9457).
                        // Returns true when the response is written, so ASP.NET Core knows the error is handled.
                        return await this._problemDetails.TryWriteAsync(context: new ProblemDetailsContext
                        {
                                // The current request and the exception that was thrown.
                                HttpContext = httpContext,
                                Exception = exception,

                                // The content the client receives.
                                ProblemDetails = new ProblemDetails
                                {
                                        // Short heading from the switch above, e.g. "Spillet er låst".
                                        Title = title,

                                        // The message from our own exception, e.g. who holds the lock.
                                        // Safe to show, because only our own domain exceptions reach this point.
                                        Detail = exception.Message,

                                        // The same status code, so the client can also read it from the JSON.
                                        Status = statusCode
                                }
                        });
                }

                private async Task ApplyCorsHeadersAsync(HttpContext httpContext)
                {
                        CorsPolicy? policy = await this._corsPolicyProvider.GetPolicyAsync(context: httpContext, policyName: CORS_POLICY_NAME);
                        if (policy is null)
                        {
                                return;
                        }

                        CorsResult result = this._corsService.EvaluatePolicy(context: httpContext, policy: policy);
                        this._corsService.ApplyResult(result: result, response: httpContext.Response);
                }
        }
}


using System.Net;
using ContentService.Sdk.Exceptions;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ScreenManagerService.Api.Common;
using ScreenManagerService.Domain.Exceptions;

namespace ScreenManagerService.Api.ExceptionHandling;

/// <summary>
/// Converts domain, request-binding, and unhandled exceptions into RFC 7807 <see cref="ProblemDetails"/> responses.
/// </summary>
/// <remarks>
/// Non-standard error middleware behavior: Re-applies the <see cref="ApiConstants.CORS_POLICY_NAME"/> policy inside
/// <see cref="TryHandleAsync"/> because ASP.NET Core's <c>ExceptionHandlerMiddleware</c> clears response headers before
/// invoking <see cref="IExceptionHandler"/>, and maps client-aborted <see cref="OperationCanceledException"/> to HTTP
/// status <c>499</c>.
/// <para>What we gain (Pros): Blazor WebAssembly clients can read 4xx/5xx <see cref="ProblemDetails"/> payloads instead of seeing opaque CORS network failures, and client disconnects do not pollute 500 error logs. What we lose (Cons): Couples exception handling to <see cref="ICorsService"/>/<see cref="ICorsPolicyProvider"/> and relies on the non-standard <c>499</c> status code.</para>
/// </remarks>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
        /// <summary>
        /// Logger used to record unhandled 5xx exceptions while keeping 4xx domain errors quiet.
        /// </summary>
        private readonly ILogger<GlobalExceptionHandler> _logger;

        /// <summary>
        /// CORS service used to re-evaluate the Blazor policy after <c>ExceptionHandlerMiddleware</c> resets headers.
        /// </summary>
        private readonly ICorsService _corsService;

        /// <summary>
        /// Policy provider used to resolve <see cref="ApiConstants.CORS_POLICY_NAME"/> dynamically per request.
        /// </summary>
        private readonly ICorsPolicyProvider _corsPolicyProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="GlobalExceptionHandler"/>.
        /// </summary>
        /// <param name="logger">Logger for recording server-side failures.</param>
        /// <param name="corsService">ASP.NET Core CORS evaluation service.</param>
        /// <param name="corsPolicyProvider">Provider resolving configured CORS policies.</param>
        public GlobalExceptionHandler(
                ILogger<GlobalExceptionHandler> logger,
                ICorsService corsService,
                ICorsPolicyProvider corsPolicyProvider)
        {
                this._logger = logger;
                this._corsService = corsService;
                this._corsPolicyProvider = corsPolicyProvider;
        }

        /// <summary>
        /// Maps the thrown <paramref name="exception"/> to an HTTP status code, re-applies CORS headers, and writes an
        /// RFC 7807 <see cref="ProblemDetails"/> JSON body.
        /// </summary>
        /// <param name="httpContext">The current HTTP context whose response is being written.</param>
        /// <param name="exception">The exception caught by <c>ExceptionHandlerMiddleware</c>.</param>
        /// <param name="cancellationToken">Cancellation token for writing the response body.</param>
        /// <returns>Always <see langword="true"/>, indicating the exception has been fully handled.</returns>
        public async ValueTask<bool> TryHandleAsync(
                HttpContext httpContext,
                Exception exception,
                CancellationToken cancellationToken)
        {
                // Treat client-initiated disconnects as 499 (Client Closed Request) without logging noise or writing a body.
                // Checking RequestAborted prevents internal upstream HttpClient timeouts (which also throw OperationCanceledException)
                // from being misclassified as client disconnects instead of logged 500 failures.
                if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
                {
                        httpContext.Response.StatusCode = 499;
                        return true;
                }

                (int statusCode, string title) = MapException(exception: exception);

                // Log only 5xx server/upstream failures as errors; 4xx outcomes represent expected domain/client rejections.
                if (statusCode >= StatusCodes.Status500InternalServerError)
                {
                        this._logger.LogError(exception: exception, message: "Unhandled exception in ScreenManagerService.Api.");
                }

                // ExceptionHandlerMiddleware clears headers before calling IExceptionHandler, so re-apply CORS before writing JSON.
                await this.ApplyCorsHeadersAsync(httpContext: httpContext);

                // Mask raw exception details on 500 responses to avoid leaking internal stack/SQL details to clients.
                ProblemDetails problem = new ProblemDetails
                {
                        Status = statusCode,
                        Title = title,
                        Detail = statusCode == StatusCodes.Status500InternalServerError ? "An unexpected error occurred." : exception.Message,
                        Instance = httpContext.Request.Path
                };

                httpContext.Response.StatusCode = statusCode;
                await httpContext.Response.WriteAsJsonAsync(value: problem, cancellationToken: cancellationToken);
                return true;
        }

        /// <summary>
        /// Translates known domain and HTTP request exceptions into their corresponding HTTP status codes and titles.
        /// </summary>
        /// <param name="exception">The exception to classify.</param>
        /// <returns>A tuple of the HTTP status code and human-readable <see cref="ProblemDetails.Title"/>.</returns>
        private static (int StatusCode, string Title) MapException(Exception exception)
        {
                return exception switch
                {
                        DomainValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
                        BadHttpRequestException => (StatusCodes.Status400BadRequest, "Malformed request"),
                        ScreenNotApprovedException => (StatusCodes.Status403Forbidden, "Screen not approved"),
                        ScreenAssetNotAllowedException => (StatusCodes.Status403Forbidden, "Asset access denied"),
                        ScreenNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
                        ScreenBusyException => (StatusCodes.Status409Conflict, "Screen is busy"),
                        // Map synchronous relay failures to 502 Bad Gateway because ScreenManagerService acted as a proxy to the screen.
                        DirectForwardFailedException => (StatusCodes.Status502BadGateway, "Direct forward failed"),
                        ContentServiceApiException ex when ex.StatusCode == HttpStatusCode.NotFound => (StatusCodes.Status404NotFound, "Upstream asset not found"),
                        ContentServiceApiException => (StatusCodes.Status502BadGateway, "Upstream content service failed"),
                        HttpRequestException => (StatusCodes.Status502BadGateway, "Upstream service unreachable"),
                        _ => (StatusCodes.Status500InternalServerError, "Internal server error")
                };
        }

        /// <summary>
        /// Re-evaluates and applies <see cref="ApiConstants.CORS_POLICY_NAME"/> headers onto the error response.
        /// </summary>
        /// <param name="httpContext">The HTTP context receiving the CORS response headers.</param>
        /// <returns>A task representing the asynchronous policy lookup and header application.</returns>
        private async Task ApplyCorsHeadersAsync(HttpContext httpContext)
        {
                // Look up the named Blazor CORS policy; skip silently if CORS was not registered or the policy is absent.
                CorsPolicy? policy = await this._corsPolicyProvider.GetPolicyAsync(context: httpContext, policyName: ApiConstants.CORS_POLICY_NAME);
                if (policy is null)
                {
                        return;
                }

                // Evaluate the Origin header and emit Access-Control-Allow-* headers onto the cleared response.
                CorsResult result = this._corsService.EvaluatePolicy(context: httpContext, policy: policy);
                this._corsService.ApplyResult(result: result, response: httpContext.Response);
        }
}


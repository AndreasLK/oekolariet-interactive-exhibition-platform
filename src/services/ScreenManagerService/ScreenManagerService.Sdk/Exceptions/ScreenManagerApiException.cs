using System.Net;

namespace ScreenManagerService.Sdk.Exceptions;

/// <summary>
/// Exception thrown by <see cref="Clients.ScreenManagerClient"/> (or Refit's <see cref="Protocol.HttpResponseErrorMapper"/>)
/// when <c>ScreenManagerService.Api</c> returns a non-success HTTP status code.
/// </summary>
/// <remarks>
/// Inherits from <see cref="HttpRequestException"/> so callers catching standard HTTP transport exceptions also catch
/// API errors, while exposing structured <see cref="ProblemDetails"/> and bounded <see cref="RawResponseBody"/>.
/// <para>
/// Non-standard exception design: Instead of surfacing raw Refit <see cref="Refit.ApiException"/> instances with
/// unbounded response strings, the SDK normalizes HTTP errors into <see cref="ScreenManagerApiException"/> and clears
/// <see cref="RawResponseBody"/> whenever <see cref="ProblemDetails"/> deserializes cleanly.
/// What we gain (Pros): Uniform error handling, no Refit dependency leaked to consumers, and bounded memory usage.
/// What we lose (Cons): Raw JSON text is discarded after <see cref="ProblemDetails"/> deserialization.
/// </para>
/// </remarks>
public sealed class ScreenManagerApiException : HttpRequestException
{
        /// <summary>
        /// Initializes a new instance of <see cref="ScreenManagerApiException"/>.
        /// </summary>
        /// <param name="statusCode">HTTP status code returned by the server.</param>
        /// <param name="message">Human-readable error summary resolved from problem details, raw body, or HTTP reason phrase.</param>
        /// <param name="problemDetails">Parsed RFC 7807 Problem Details payload, or <see langword="null"/> for non-JSON/malformed responses.</param>
        /// <param name="rawResponseBody">
        /// Bounded UTF-8 error body (at most 16 KiB) preserved only when <paramref name="problemDetails"/> is <see langword="null"/>.
        /// </param>
        /// <param name="innerException">Optional underlying exception (such as Refit's <see cref="Refit.ApiException"/> when mapped by fallback).</param>
        public ScreenManagerApiException(
                HttpStatusCode statusCode,
                string message,
                ScreenManagerProblemDetails? problemDetails = null,
                string? rawResponseBody = null,
                Exception? innerException = null)
                : base(message: message, inner: innerException, statusCode: statusCode)
        {
                // Persist parsed RFC 7807 diagnostics and fallback raw body for caller inspection.
                this.ProblemDetails = problemDetails;
                this.RawResponseBody = rawResponseBody;
        }

        /// <summary>
        /// Gets the parsed RFC 7807 Problem Details payload, or <see langword="null"/> when the error response was not valid Problem Details JSON.
        /// </summary>
        /// <remarks>
        /// Mutually exclusive with <see cref="RawResponseBody"/>: when <see cref="ProblemDetails"/> is populated,
        /// <see cref="RawResponseBody"/> is intentionally <see langword="null"/>.
        /// </remarks>
        public ScreenManagerProblemDetails? ProblemDetails { get; }

        /// <summary>
        /// Gets the bounded raw response body (capped at <see cref="Common.SdkConstants.MAX_ERROR_BODY_BYTES"/>) when
        /// <see cref="ProblemDetails"/> could not be parsed; <see langword="null"/> when <see cref="ProblemDetails"/> is present or body was empty.
        /// </summary>
        public string? RawResponseBody { get; }
}


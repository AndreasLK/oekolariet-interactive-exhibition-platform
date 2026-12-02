using System.Text;
using System.Text.Json;
using Refit;
using ScreenManagerService.Sdk.Common;
using ScreenManagerService.Sdk.Exceptions;

namespace ScreenManagerService.Sdk.Protocol;

/// <summary>
/// Translates Refit <see cref="ApiException"/> instances into bounded <see cref="ScreenManagerApiException"/> instances
/// with parsed RFC 7807 <see cref="ScreenManagerProblemDetails"/>.
/// </summary>
/// <remarks>
/// Serves as the defensive fallback alongside <see cref="HttpResponseErrorMapper"/>: when Refit is configured via
/// <see cref="RefitSettingsFactory"/>, <see cref="HttpResponseErrorMapper"/> throws <see cref="ScreenManagerApiException"/>
/// directly from the HTTP pipeline; when <see cref="Clients.ScreenManagerClient"/> wraps a custom or default Refit
/// instance, this mapper guarantees callers still receive <see cref="ScreenManagerApiException"/>.
/// <para>
/// What we gain (Pros): Uniform <see cref="ScreenManagerApiException"/> contract even when <see cref="IScreenManagerEndpoints"/>
/// is mocked in tests or registered without <see cref="RefitSettingsFactory"/>.
/// What we lose (Cons): Maintains a second ProblemDetails deserialization path alongside <see cref="HttpResponseErrorMapper"/>.
/// </para>
/// </remarks>
public static class RefitExceptionMapper
{
        /// <summary>
        /// Converts a Refit <see cref="ApiException"/> into a bounded <see cref="ScreenManagerApiException"/>.
        /// </summary>
        /// <param name="apiException">The Refit <see cref="ApiException"/> caught by <see cref="Clients.ScreenManagerClient"/>.</param>
        /// <returns>
        /// A <see cref="ScreenManagerApiException"/> preserving HTTP status code, parsed problem details, and bounded
        /// fallback body with <paramref name="apiException"/> retained as <see cref="Exception.InnerException"/>.
        /// </returns>
        public static ScreenManagerApiException ToScreenManagerApiException(ApiException apiException)
        {
                // Cap error payloads at 16 KiB UTF-8 to match HttpResponseErrorMapper even on unconfigured Refit pipelines.
                string? boundedBody = TruncateUtf8WithinLimit(content: apiException.Content);
                string? mediaType = apiException.ContentHeaders?.ContentType?.MediaType;
                ScreenManagerProblemDetails? problem = TryDeserializeProblemDetails(rawBody: boundedBody, mediaType: mediaType);

                // Resolve the clearest message from ProblemDetails before falling back to raw text or HTTP reason/message.
                string message = problem?.Detail
                        ?? problem?.Title
                        ?? boundedBody
                        ?? apiException.ReasonPhrase
                        ?? apiException.Message;

                // Omit rawResponseBody when ProblemDetails parsed cleanly to avoid duplicating structured diagnostics.
                // Retain apiException as InnerException on this fallback path because it already exists and carries
                // request URI/method metadata for troubleshooting (whereas the primary path avoids allocating ApiException).
                return new ScreenManagerApiException(
                        statusCode: apiException.StatusCode,
                        message: message,
                        problemDetails: problem,
                        rawResponseBody: problem is null ? boundedBody : null,
                        innerException: apiException);
        }

        /// <summary>
        /// Truncates an error body string to at most <see cref="SdkConstants.MAX_ERROR_BODY_BYTES"/> UTF-8 bytes.
        /// </summary>
        /// <param name="content">The raw error response body from <see cref="ApiException.Content"/>.</param>
        /// <returns>The bounded error string, or <see langword="null"/> when empty or whitespace.</returns>
        private static string? TruncateUtf8WithinLimit(string? content)
        {
                if (string.IsNullOrWhiteSpace(value: content))
                {
                        return null;
                }

                // Measure in UTF-8 bytes rather than UTF-16 char count so the diagnostic cap matches wire byte limits.
                byte[] bytes = Encoding.UTF8.GetBytes(s: content);
                if (bytes.Length <= SdkConstants.MAX_ERROR_BODY_BYTES)
                {
                        return content;
                }

                // Slicing at a fixed byte ceiling can split a trailing multi-byte UTF-8 character into U+FFFD;
                // accepted in exchange for a strict, predictable memory cap.
                return Encoding.UTF8.GetString(bytes: bytes, index: 0, count: SdkConstants.MAX_ERROR_BODY_BYTES);
        }

        /// <summary>
        /// Attempts to deserialize RFC 7807 <see cref="ScreenManagerProblemDetails"/> when the content type is JSON.
        /// </summary>
        /// <param name="rawBody">The bounded error response body.</param>
        /// <param name="mediaType">The HTTP <c>Content-Type</c> media type.</param>
        /// <returns>Deserialized problem details, or <see langword="null"/> for non-JSON, truncated, or malformed JSON.</returns>
        private static ScreenManagerProblemDetails? TryDeserializeProblemDetails(string? rawBody, string? mediaType)
        {
                // Skip deserialization when body or media type is missing (e.g., proxy HTML pages or empty 502 responses).
                if (string.IsNullOrWhiteSpace(value: rawBody) || string.IsNullOrWhiteSpace(value: mediaType))
                {
                        return null;
                }

                // Accept application/json, application/problem+json, and vendor +json media types.
                bool isJson = mediaType.Contains(value: "json", comparisonType: StringComparison.OrdinalIgnoreCase);
                if (!isJson)
                {
                        return null;
                }

                try
                {
                        return JsonSerializer.Deserialize<ScreenManagerProblemDetails>(json: rawBody, options: SdkConstants.JSON_SERIALIZER_OPTIONS);
                }
                catch (JsonException)
                {
                        // Truncated JSON (>16 KiB) or unexpected JSON schemas degrade gracefully to RawResponseBody.
                        return null;
                }
        }
}


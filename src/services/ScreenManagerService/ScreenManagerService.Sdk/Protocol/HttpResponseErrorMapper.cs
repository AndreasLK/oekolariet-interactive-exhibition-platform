using System.Net;
using System.Text;
using System.Text.Json;
using ScreenManagerService.Sdk.Common;
using ScreenManagerService.Sdk.Exceptions;

namespace ScreenManagerService.Sdk.Protocol;

/// <summary>
/// Maps failed <see cref="HttpResponseMessage"/> responses into bounded <see cref="ScreenManagerApiException"/> instances
/// for Refit's <see cref="Refit.RefitSettings.ExceptionFactory"/>.
/// </summary>
/// <remarks>
/// Non-standard error body bounding: Instead of letting Refit buffer full error response bodies into
/// <see cref="Refit.ApiException.Content"/>, this mapper streams at most <see cref="SdkConstants.MAX_ERROR_BODY_BYTES"/>
/// (16 KiB) and clears <see cref="ScreenManagerApiException.RawResponseBody"/> when RFC 7807 JSON parses cleanly.
/// <para>
/// What we gain (Pros): Predictable memory footprint immune to multi-megabyte reverse-proxy HTML error pages, and no
/// duplicated diagnostic payloads. What we lose (Cons): Non-JSON error bodies exceeding 16 KiB are truncated, and raw
/// JSON text is discarded once deserialized into <see cref="ScreenManagerProblemDetails"/>.
/// </para>
/// </remarks>
public static class HttpResponseErrorMapper
{
        /// <summary>
        /// Inspects an HTTP response and returns <see langword="null"/> for 2xx statuses, or a
        /// <see cref="ScreenManagerApiException"/> for non-success statuses.
        /// </summary>
        /// <param name="response">The <see cref="HttpResponseMessage"/> received by Refit.</param>
        /// <returns>
        /// <see langword="null"/> when <see cref="HttpResponseMessage.IsSuccessStatusCode"/> is <see langword="true"/>;
        /// otherwise a populated <see cref="ScreenManagerApiException"/>.
        /// </returns>
        public static async Task<Exception?> CreateExceptionOrNullAsync(HttpResponseMessage response)
        {
                // Returning null tells Refit that the response succeeded and deserialization should proceed normally.
                if (response.IsSuccessStatusCode)
                {
                        return null;
                }

                // Stream at most 16 KiB so oversized upstream/proxy HTML error pages cannot trigger LOH allocations.
                string? rawBody = await ReadBoundedBodyAsync(content: response.Content).ConfigureAwait(continueOnCapturedContext: false);
                string? mediaType = response.Content.Headers.ContentType?.MediaType;
                ScreenManagerProblemDetails? problem = TryDeserializeProblemDetails(rawBody: rawBody, mediaType: mediaType);
                string message = BuildErrorMessage(
                        statusCode: response.StatusCode,
                        reasonPhrase: response.ReasonPhrase,
                        problem: problem,
                        rawBody: rawBody);

                // Omit rawResponseBody when ProblemDetails parsed cleanly to avoid storing duplicate JSON diagnostics.
                return new ScreenManagerApiException(
                        statusCode: response.StatusCode,
                        message: message,
                        problemDetails: problem,
                        rawResponseBody: problem is null ? rawBody : null);
        }

        /// <summary>
        /// Reads up to <see cref="SdkConstants.MAX_ERROR_BODY_BYTES"/> UTF-8 bytes from <paramref name="content"/>.
        /// </summary>
        /// <param name="content">The HTTP response content, or <see langword="null"/> when absent.</param>
        /// <returns>The decoded UTF-8 string, or <see langword="null"/> when empty or absent.</returns>
        private static async Task<string?> ReadBoundedBodyAsync(HttpContent? content)
        {
                if (content is null)
                {
                        return null;
                }

                // Read directly from the underlying stream in a fixed 16 KiB buffer rather than calling ReadAsStringAsync,
                // which would buffer arbitrarily large error responses in memory.
                // await using disposes the stream immediately after reaching the 16 KiB cap so oversized payloads are aborted early.
                await using Stream stream = await content.ReadAsStreamAsync().ConfigureAwait(continueOnCapturedContext: false);
                byte[] buffer = new byte[SdkConstants.MAX_ERROR_BODY_BYTES];
                int totalRead = 0;

                // Loop until EOF or the 16 KiB ceiling is reached, since a single Stream.ReadAsync may return partial chunks.
                while (totalRead < buffer.Length)
                {
                        int bytesRead = await stream.ReadAsync(buffer: buffer.AsMemory(start: totalRead, length: buffer.Length - totalRead)).ConfigureAwait(continueOnCapturedContext: false);
                        if (bytesRead == 0)
                        {
                                break;
                        }

                        totalRead += bytesRead;
                }

                // Slicing at a fixed byte limit can split a trailing multi-byte UTF-8 sequence (yielding U+FFFD);
                // that minor display artifact is accepted in exchange for a strict memory ceiling.
                return totalRead == 0 ? null : Encoding.UTF8.GetString(bytes: buffer, index: 0, count: totalRead);
        }

        /// <summary>
        /// Attempts to deserialize RFC 7807 <see cref="ScreenManagerProblemDetails"/> when the response advertises a JSON media type.
        /// </summary>
        /// <param name="rawBody">The bounded error response body.</param>
        /// <param name="mediaType">The HTTP <c>Content-Type</c> media type.</param>
        /// <returns>Parsed problem details, or <see langword="null"/> for non-JSON, truncated, or malformed payloads.</returns>
        private static ScreenManagerProblemDetails? TryDeserializeProblemDetails(string? rawBody, string? mediaType)
        {
                // Skip JSON parsing for empty bodies or HTML/plain-text error pages from gateways/proxies.
                if (string.IsNullOrWhiteSpace(value: rawBody) || !IsJsonMediaType(mediaType: mediaType))
                {
                        return null;
                }

                try
                {
                        return JsonSerializer.Deserialize<ScreenManagerProblemDetails>(json: rawBody, options: SdkConstants.JSON_SERIALIZER_OPTIONS);
                }
                catch (JsonException)
                {
                        // Truncated JSON (>16 KiB) or non-standard JSON error bodies fall back cleanly to RawResponseBody.
                        return null;
                }
        }

        /// <summary>
        /// Determines whether the HTTP <c>Content-Type</c> media type represents JSON or Problem Details JSON.
        /// </summary>
        /// <param name="mediaType">The media type string (without parameters).</param>
        /// <returns><see langword="true"/> for <c>application/problem+json</c>, <c>application/json</c>, or <c>*+json</c>; otherwise <see langword="false"/>.</returns>
        private static bool IsJsonMediaType(string? mediaType)
        {
                if (string.IsNullOrWhiteSpace(value: mediaType))
                {
                        return false;
                }

                // Match RFC 7807 (application/problem+json), plain JSON, and vendor structured syntax suffixes (+json).
                return mediaType.Equals(value: "application/problem+json", comparisonType: StringComparison.OrdinalIgnoreCase)
                        || mediaType.Equals(value: "application/json", comparisonType: StringComparison.OrdinalIgnoreCase)
                        || mediaType.EndsWith(value: "+json", comparisonType: StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Selects the most informative human-readable error message from available diagnostics.
        /// </summary>
        /// <param name="statusCode">HTTP status code of the failed response.</param>
        /// <param name="reasonPhrase">HTTP reason phrase from the response line, if any.</param>
        /// <param name="problem">Deserialized RFC 7807 Problem Details, if available.</param>
        /// <param name="rawBody">Bounded raw response body, if available.</param>
        /// <returns>The resolved exception message string.</returns>
        private static string BuildErrorMessage(
                HttpStatusCode statusCode,
                string? reasonPhrase,
                ScreenManagerProblemDetails? problem,
                string? rawBody)
        {
                // Precedence: specific ProblemDetails.Detail -> ProblemDetails.Title -> raw body -> HTTP reason phrase -> status code fallback.
                if (!string.IsNullOrWhiteSpace(value: problem?.Detail))
                {
                        return problem.Detail;
                }

                if (!string.IsNullOrWhiteSpace(value: problem?.Title))
                {
                        return problem.Title;
                }

                if (!string.IsNullOrWhiteSpace(value: rawBody))
                {
                        return rawBody;
                }

                return string.IsNullOrWhiteSpace(value: reasonPhrase)
                        ? $"ScreenManager API request failed with status {(int)statusCode}."
                        : reasonPhrase;
        }
}


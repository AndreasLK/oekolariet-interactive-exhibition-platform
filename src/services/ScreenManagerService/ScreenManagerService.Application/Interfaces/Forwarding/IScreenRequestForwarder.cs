using ScreenManagerService.Application.Models;

namespace ScreenManagerService.Application.Interfaces;

/// <summary>
/// Forwards HTTP requests directly to a screen's reachable base URL.
/// </summary>
/// <remarks>
/// Non-standard best-effort LAN forwarding: Uses an explicit non-throwing <see cref="ForwardHttpResult"/> contract
/// with per-attempt <c>idempotencyCommandId</c> (<c>X-Command-Id</c>) headers and SSRF validation instead of throwing transport exceptions.
/// <para>
/// What we gain (Pros): Seamless fallback to the SQL command queue in <see cref="ScreenManagerService.Application.CommandHandlers.DispatchScreenRequestCommandHandler"/> whenever a kiosk is behind NAT, powered off, or times out.
/// What we lose (Cons): Transport failures are represented in <see cref="ForwardHttpResult.FailureReason"/> rather than typed exceptions.
/// </para>
/// </remarks>
public interface IScreenRequestForwarder
{
        /// <summary>
        /// Sends an HTTP request directly to <paramref name="reachableBaseUrl"/> with a bounded timeout and returns the outcome.
        /// </summary>
        /// <param name="reachableBaseUrl">The screen's self-reported or admin-configured HTTP(S) base URL.</param>
        /// <param name="httpMethod">The HTTP verb to issue (defaults to <c>POST</c> when omitted by callers).</param>
        /// <param name="targetPath">The relative request path appended to <paramref name="reachableBaseUrl"/>.</param>
        /// <param name="payloadJson">Optional JSON request body sent with <c>application/json</c> content type.</param>
        /// <param name="headers">Optional custom HTTP headers attached to the outbound request.</param>
        /// <param name="idempotencyCommandId">Unique command identifier forwarded via <c>X-Command-Id</c> so screens can deduplicate retried pushes.</param>
        /// <param name="cancellationToken">A token to cancel the outbound HTTP request.</param>
        /// <returns>A <see cref="ForwardHttpResult"/> describing HTTP success, status/body, or failure reason.</returns>
        public Task<ForwardHttpResult> ForwardAsync(
                string reachableBaseUrl,
                string httpMethod,
                string targetPath,
                string? payloadJson,
                IReadOnlyDictionary<string, string>? headers,
                Guid idempotencyCommandId,
                CancellationToken cancellationToken = default);
}


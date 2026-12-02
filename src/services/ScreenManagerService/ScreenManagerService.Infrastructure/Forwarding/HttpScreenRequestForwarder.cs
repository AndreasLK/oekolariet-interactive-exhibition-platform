using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Models;
using ScreenManagerService.Application.Options;

namespace ScreenManagerService.Infrastructure.Forwarding;

/// <summary>
/// Forwards HTTP requests directly to reachable exhibition screens via <see cref="IHttpClientFactory"/>.
/// </summary>
/// <remarks>
/// Non-standard HTTP forwarding: Pushes commands directly to a screen's <c>ReachableBaseUrl</c> with a bounded
/// per-request timeout and an <c>X-Command-Id</c> idempotency header instead of relying solely on pull-based command queues.
/// <para>
/// What we gain (Pros): Sub-second command delivery for LAN-reachable screens without waiting for the next heartbeat poll,
/// while preserving safe fallback to the SQL command queue when a direct push times out or fails.
/// What we lose (Cons): Requires network reachability from the API container to the screen subnet and expects screens
/// to deduplicate repeated deliveries using <c>X-Command-Id</c>.
/// </para>
/// </remarks>
public sealed class HttpScreenRequestForwarder : IScreenRequestForwarder
{
        /// <summary>Named <see cref="HttpClient"/> registered in DI for direct screen forwarding.</summary>
        public const string HTTP_CLIENT_NAME = "ScreenDirectForwarder";

        /// <summary>HTTP header carrying the command GUID so screens can deduplicate direct pushes and heartbeat retries.</summary>
        private const string IDEMPOTENCY_HEADER_NAME = "X-Command-Id";

        /// <summary>Factory producing pooled <see cref="HttpClient"/> instances for <see cref="HTTP_CLIENT_NAME"/>.</summary>
        private readonly IHttpClientFactory _httpClientFactory;

        /// <summary>Options supplying <see cref="ScreenManagerOptions.DirectForwardTimeoutSeconds"/> and SSRF network policy.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="HttpScreenRequestForwarder"/>.
        /// </summary>
        /// <param name="httpClientFactory">Factory used to resolve the named forwarding <see cref="HttpClient"/>.</param>
        /// <param name="options">Configured forwarding timeout and private-network policy options.</param>
        public HttpScreenRequestForwarder(IHttpClientFactory httpClientFactory, IOptions<ScreenManagerOptions> options)
        {
                this._httpClientFactory = httpClientFactory;
                this._options = options;
        }

        /// <summary>
        /// Validates the target screen URL against SSRF policy and sends a bounded-timeout HTTP request directly to the screen.
        /// </summary>
        /// <remarks>
        /// Transport failures, non-success HTTP status codes, and forwarding timeouts are returned as a failed
        /// <see cref="ForwardHttpResult"/> rather than thrown, allowing application handlers to enqueue or surface errors cleanly.
        /// </remarks>
        /// <param name="reachableBaseUrl">The screen-reported HTTP(S) base URL.</param>
        /// <param name="httpMethod">The HTTP verb to execute (defaults to <c>POST</c> when blank).</param>
        /// <param name="targetPath">The relative path on the screen API to invoke.</param>
        /// <param name="payloadJson">Optional JSON request body.</param>
        /// <param name="headers">Optional extra request headers forwarded to the screen.</param>
        /// <param name="idempotencyCommandId">Command identifier attached via <c>X-Command-Id</c> for deduplication.</param>
        /// <param name="cancellationToken">Caller cancellation token (distinct from the per-request forward timeout).</param>
        /// <returns>A <see cref="ForwardHttpResult"/> capturing success, status code, response body, or failure reason.</returns>
        /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> itself is canceled by the caller.</exception>
        public async Task<ForwardHttpResult> ForwardAsync(
                string reachableBaseUrl,
                string httpMethod,
                string targetPath,
                string? payloadJson,
                IReadOnlyDictionary<string, string>? headers,
                Guid idempotencyCommandId,
                CancellationToken cancellationToken = default)
        {
                // Enforce scheme and SSRF host rules before creating an HttpRequestMessage or opening any socket.
                if (!ReachableUrlValidator.TryBuildSafeTargetUri(
                        reachableBaseUrl: reachableBaseUrl,
                        targetPath: targetPath,
                        allowPrivateNetworks: this._options.Value.AllowPrivateNetworkForwarding,
                        targetUri: out Uri? targetUri,
                        rejectionReason: out string? rejectionReason) || targetUri is null)
                {
                        return new ForwardHttpResult(Succeeded: false, StatusCode: null, ResponseBody: null, FailureReason: rejectionReason);
                }

                using HttpRequestMessage request = BuildRequestMessage(
                        targetUri: targetUri,
                        httpMethod: httpMethod,
                        payloadJson: payloadJson,
                        headers: headers,
                        idempotencyCommandId: idempotencyCommandId);

                return await this.SendWithTimeoutAsync(request: request, cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Executes <paramref name="request"/> using a linked timeout <see cref="CancellationTokenSource"/> and maps transport errors.
        /// </summary>
        /// <remarks>
        /// Uses a linked <see cref="CancellationTokenSource"/> instead of mutating <see cref="HttpClient.Timeout"/> so the
        /// pooled <see cref="HttpClient"/> remains thread-safe and honors dynamic <see cref="ScreenManagerOptions"/> changes.
        /// </remarks>
        /// <param name="request">The prepared outbound <see cref="HttpRequestMessage"/>.</param>
        /// <param name="cancellationToken">Outer caller cancellation token.</param>
        /// <returns>The normalized <see cref="ForwardHttpResult"/> for the attempt.</returns>
        /// <exception cref="OperationCanceledException">Propagates if <paramref name="cancellationToken"/> is canceled.</exception>
        private async Task<ForwardHttpResult> SendWithTimeoutAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
                HttpClient client = this._httpClientFactory.CreateClient(name: HTTP_CLIENT_NAME);
                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token: cancellationToken);

                // Clamp timeout to at least 1 second so misconfigured zero/negative values do not cancel every request immediately.
                timeoutCts.CancelAfter(delay: TimeSpan.FromSeconds(seconds: Math.Max(val1: 1, val2: this._options.Value.DirectForwardTimeoutSeconds)));

                try
                {
                        using HttpResponseMessage response = await client.SendAsync(request: request, cancellationToken: timeoutCts.Token);
                        string body = await response.Content.ReadAsStringAsync(cancellationToken: timeoutCts.Token);
                        bool succeeded = response.IsSuccessStatusCode;

                        return new ForwardHttpResult(
                                Succeeded: succeeded,
                                StatusCode: (int)response.StatusCode,
                                ResponseBody: body,
                                FailureReason: succeeded ? null : $"Upstream screen returned status {(int)response.StatusCode}.");
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                        // Only treat OperationCanceledException as a forward timeout when the outer caller token is still active;
                        // if the caller canceled the request, let OperationCanceledException propagate naturally.
                        return new ForwardHttpResult(Succeeded: false, StatusCode: null, ResponseBody: null, FailureReason: "Direct screen request timed out.");
                }
                catch (HttpRequestException ex)
                {
                        // Convert DNS, socket refusal, or TLS failures into a structured result so callers can fall back to queuing.
                        return new ForwardHttpResult(Succeeded: false, StatusCode: null, ResponseBody: null, FailureReason: ex.Message);
                }
        }

        /// <summary>
        /// Constructs an <see cref="HttpRequestMessage"/> with normalized verb, idempotency header, custom headers, and JSON body.
        /// </summary>
        /// <param name="targetUri">The validated absolute target URI on the screen.</param>
        /// <param name="httpMethod">The requested HTTP method, defaulting to <c>POST</c> if null or whitespace.</param>
        /// <param name="payloadJson">Optional JSON body serialized as UTF-8 <c>application/json</c>.</param>
        /// <param name="headers">Optional caller-supplied headers added without strict validation.</param>
        /// <param name="idempotencyCommandId">Command GUID written to the <c>X-Command-Id</c> header.</param>
        /// <returns>A new <see cref="HttpRequestMessage"/> owned and disposed by the caller.</returns>
        private static HttpRequestMessage BuildRequestMessage(
                Uri targetUri,
                string httpMethod,
                string? payloadJson,
                IReadOnlyDictionary<string, string>? headers,
                Guid idempotencyCommandId)
        {
                // Default blank methods to POST and canonicalize casing before constructing HttpMethod.
                HttpMethod method = new HttpMethod(method: string.IsNullOrWhiteSpace(value: httpMethod) ? "POST" : httpMethod.Trim().ToUpperInvariant());
                HttpRequestMessage request = new HttpRequestMessage(method: method, requestUri: targetUri);

                // Always stamp X-Command-Id ("D" hyphenated UUID format) so screens can safely ignore duplicate retries.
                request.Headers.TryAddWithoutValidation(name: IDEMPOTENCY_HEADER_NAME, value: idempotencyCommandId.ToString(format: "D"));

                if (headers is not null)
                {
                        // Use TryAddWithoutValidation so custom headers or non-standard token formats pass through unchanged;
                        // content-level headers are ignored here if HttpRequestMessage.Headers rejects them.
                        foreach (KeyValuePair<string, string> pair in headers)
                        {
                                request.Headers.TryAddWithoutValidation(name: pair.Key, value: pair.Value);
                        }
                }

                // Omit StringContent when payloadJson is blank so GET/POST trigger calls without bodies stay bodyless.
                if (!string.IsNullOrWhiteSpace(value: payloadJson))
                {
                        request.Content = new StringContent(content: payloadJson, encoding: Encoding.UTF8, mediaType: MediaTypeNames.Application.Json);
                }

                return request;
        }
}


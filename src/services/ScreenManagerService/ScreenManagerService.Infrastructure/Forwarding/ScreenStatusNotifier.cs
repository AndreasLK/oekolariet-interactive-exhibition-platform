using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Options;

namespace ScreenManagerService.Infrastructure.Forwarding;

/// <summary>
/// Logs offline screen transitions and optionally dispatches a best-effort webhook to <see cref="ScreenManagerOptions.UiEditorBaseUrl"/>.
/// </summary>
/// <remarks>
/// Non-standard offline notification: Logs structured warnings and posts a best-effort HTTP webhook directly to
/// <see cref="ScreenManagerOptions.UiEditorBaseUrl"/> instead of publishing integration events via a durable outbox or message broker.
/// <para>
/// What we gain (Pros): Immediate UI editor alerting with zero broker setup and graceful degradation when
/// <see cref="ScreenManagerOptions.UiEditorBaseUrl"/> is omitted or temporarily unreachable.
/// What we lose (Cons): Webhook delivery is fire-and-forget without retry queues or guaranteed delivery if the UI editor is down during a sweep.
/// </para>
/// </remarks>
public sealed class ScreenStatusNotifier : IScreenStatusNotifier
{
        /// <summary>Named <see cref="HttpClient"/> registered in DI for optional offline webhook notifications.</summary>
        public const string WEBHOOK_CLIENT_NAME = "ScreenStatusWebhook";

        /// <summary>Factory producing pooled <see cref="HttpClient"/> instances for <see cref="WEBHOOK_CLIENT_NAME"/>.</summary>
        private readonly IHttpClientFactory _httpClientFactory;

        /// <summary>Options supplying the optional <see cref="ScreenManagerOptions.UiEditorBaseUrl"/> webhook target.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Structured logger recording offline transitions and any webhook delivery warnings.</summary>
        private readonly ILogger<ScreenStatusNotifier> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenStatusNotifier"/>.
        /// </summary>
        /// <param name="httpClientFactory">Factory used to create the webhook <see cref="HttpClient"/>.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> containing the optional UI editor URL.</param>
        /// <param name="logger">Structured logger for offline presence alerts and webhook failures.</param>
        public ScreenStatusNotifier(
                IHttpClientFactory httpClientFactory,
                IOptions<ScreenManagerOptions> options,
                ILogger<ScreenStatusNotifier> logger)
        {
                this._httpClientFactory = httpClientFactory;
                this._options = options;
                this._logger = logger;
        }

        /// <summary>
        /// Emits a structured warning log for screens that transitioned offline and optionally POSTs a webhook notification.
        /// </summary>
        /// <remarks>
        /// Swallows <see cref="HttpRequestException"/> and <see cref="TaskCanceledException"/> so transient UI editor
        /// outages or timeouts never interrupt <see cref="BackgroundServices.ScreenHealthMonitorWorker"/>.
        /// </remarks>
        /// <param name="screenIds">The identifiers of screens that transitioned from online to offline.</param>
        /// <param name="detectedAtUtc">The UTC timestamp when the offline sweep detected the timeout.</param>
        /// <param name="cancellationToken">Token used to cancel the outbound webhook HTTP POST.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous log and webhook operation.</returns>
        public async Task NotifyScreensOfflineAsync(
                IReadOnlyList<Guid> screenIds,
                DateTimeOffset detectedAtUtc,
                CancellationToken cancellationToken = default)
        {
                // Avoid noisy empty log entries or unnecessary HTTP calls when no screens changed state.
                if (screenIds.Count == 0)
                {
                        return;
                }

                // Always emit a structured warning log first so monitoring/alerting pipelines see offline events
                // even in environments where UiEditorBaseUrl is not configured.
                this._logger.LogWarning(
                        message: "Detected {OfflineCount} screen(s) offline at {DetectedAtUtc}: {ScreenIds}",
                        screenIds.Count,
                        detectedAtUtc,
                        string.Join(separator: ", ", values: screenIds));

                // Skip webhook delivery silently if UiEditorBaseUrl is unset or malformed.
                string? baseUrl = this._options.Value.UiEditorBaseUrl;
                if (string.IsNullOrWhiteSpace(value: baseUrl) || !Uri.TryCreate(uriString: baseUrl, uriKind: UriKind.Absolute, result: out Uri? baseUri))
                {
                        return;
                }

                try
                {
                        HttpClient client = this._httpClientFactory.CreateClient(name: WEBHOOK_CLIENT_NAME);

                        // Relative combination follows RFC 3986: a base URL with a sub-path should end with '/'
                        // so "api/webhooks/screens-offline" appends under it instead of replacing the final segment.
                        Uri webhookUri = new Uri(baseUri: baseUri, relativeUri: "api/webhooks/screens-offline");
                        await client.PostAsJsonAsync(
                                requestUri: webhookUri,
                                value: new { ScreenIds = screenIds, DetectedAtUtc = detectedAtUtc },
                                cancellationToken: cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                {
                        // Degrade gracefully: TaskCanceledException covers both HttpClient timeouts and host shutdown,
                        // so neither webhook timeouts nor transient network errors crash the background health monitor.
                        this._logger.LogWarning(exception: ex, message: "Failed to deliver offline screen webhook to {UiEditorBaseUrl}.", baseUrl);
                }
        }
}


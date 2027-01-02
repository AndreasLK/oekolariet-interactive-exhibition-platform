using System.Net.Http.Json;
using ContentService.Application.Interfaces;
using ContentService.Application.Models;
using ContentService.Application.Options;
using Dapr;
using Dapr.Client;
using Microsoft.Extensions.Options;

namespace ContentService.Infrastructure.Nodes;

/// <summary>
/// Asks all ContentService nodes a question through Dapr Pub/Sub and uses the first reply.
/// </summary>
internal sealed class DaprPoolCoordinator : IPoolCoordinator
{
        public const string INVOKE_CLIENT_NAME = "dapr-invoke";
        public const string LOCATE_IMAGE_TOPIC = "content.pool.locate-image";
        public const string UPLOAD_OFFER_TOPIC = "content.pool.upload-offer";

        private const string DAPR_APP_ID_PREFIX = "contentservice-";
        private const int DEFAULT_TIMEOUT_SECONDS = 5;

        private readonly DaprClient _daprClient;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ContentStorageOptions _options;
        private readonly string _localAppId;
        private readonly PendingPoolReplyRegistry _replyRegistry = new();

        public DaprPoolCoordinator(
                DaprClient daprClient,
                IHttpClientFactory httpClientFactory,
                IOptions<ContentStorageOptions> options)
        {
                ArgumentNullException.ThrowIfNull(daprClient);
                ArgumentNullException.ThrowIfNull(httpClientFactory);
                ArgumentNullException.ThrowIfNull(options);

                this._daprClient = daprClient;
                this._httpClientFactory = httpClientFactory;
                this._options = options.Value;
                this._localAppId = $"{DAPR_APP_ID_PREFIX}{this._options.StorageNodeId.Trim().ToLowerInvariant()}";
        }

        /// <inheritdoc />
        public Task<PoolNodeOffer?> LocateImageOwnerAsync(Guid imageId, CancellationToken cancellationToken)
        {
                return this.PublishAndAwaitFirstReplyAsync(
                        topic: LOCATE_IMAGE_TOPIC,
                        buildPayload: correlationId => new
                        {
                                CorrelationId = correlationId,
                                ImageId = imageId,
                                ReplyToAppId = this._localAppId
                        },
                        cancellationToken: cancellationToken);
        }

        /// <inheritdoc />
        public Task<PoolNodeOffer?> RequestHealthyUploadOfferAsync(long requiredBytes, CancellationToken cancellationToken)
        {
                return this.PublishAndAwaitFirstReplyAsync(
                        topic: UPLOAD_OFFER_TOPIC,
                        buildPayload: correlationId => new
                        {
                                CorrelationId = correlationId,
                                RequiredBytes = requiredBytes,
                                ReplyToAppId = this._localAppId
                        },
                        cancellationToken: cancellationToken);
        }

        /// <inheritdoc />
        public void CompletePendingRequest(Guid correlationId, PoolNodeOffer offer)
        {
                this._replyRegistry.Complete(correlationId: correlationId, offer: offer);
        }

        /// <inheritdoc />
        public async Task SendReplyAsync(
                string? replyToAppId,
                string? replyTopic,
                Guid correlationId,
                PoolNodeOffer offer,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(offer);

                // Pub/Sub: reply on a topic, if the caller asked for that.
                if (!string.IsNullOrWhiteSpace(replyTopic))
                {
                        await this._daprClient.PublishEventAsync(
                                pubsubName: this._options.PubSubName,
                                topicName: replyTopic.Trim(),
                                data: new { CorrelationId = correlationId, Offer = offer },
                                cancellationToken: cancellationToken);
                }

                if (string.IsNullOrWhiteSpace(replyToAppId))
                {
                        return;
                }

                // This node asked the question itself, so no network call is needed.
                if (string.Equals(a: replyToAppId, b: this._localAppId, comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        this._replyRegistry.Complete(correlationId: correlationId, offer: offer);
                        return;
                }

                // Service invocation: call the node that asked. The app-id is the host name.
                HttpClient client = this._httpClientFactory.CreateClient(name: INVOKE_CLIENT_NAME);
                using HttpResponseMessage response = await client.PostAsJsonAsync(
                        requestUri: $"http://{replyToAppId}/api/v1/pool/replies/{correlationId:D}",
                        value: offer,
                        cancellationToken: cancellationToken);
        }

        private async Task<PoolNodeOffer?> PublishAndAwaitFirstReplyAsync<TPayload>(
                string topic,
                Func<Guid, TPayload> buildPayload,
                CancellationToken cancellationToken)
        {
                Guid correlationId = Guid.NewGuid();
                TaskCompletionSource<PoolNodeOffer> firstReply = this._replyRegistry.Register(correlationId: correlationId);

                int timeoutSeconds = this._options.PoolRequestTimeoutSeconds > 0
                        ? this._options.PoolRequestTimeoutSeconds
                        : DEFAULT_TIMEOUT_SECONDS;

                using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(delay: TimeSpan.FromSeconds(timeoutSeconds));

                try
                {
                        await this._daprClient.PublishEventAsync(
                                pubsubName: this._options.PubSubName,
                                topicName: topic,
                                data: buildPayload(correlationId),
                                cancellationToken: timeoutCts.Token);

                        return await firstReply.Task.WaitAsync(cancellationToken: timeoutCts.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                        // No node replied in time.
                        return null;
                }
                catch (DaprException)
                {
                        // No sidecar is running, so there are no other nodes to ask.
                        cancellationToken.ThrowIfCancellationRequested();
                        return null;
                }
                finally
                {
                        this._replyRegistry.Remove(correlationId: correlationId);
                }
        }
}

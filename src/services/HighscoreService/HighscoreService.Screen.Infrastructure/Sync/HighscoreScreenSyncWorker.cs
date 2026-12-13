using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HighscoreService.Application.Common;
using HighscoreService.Application.Interfaces;
using HighscoreService.Application.Models;
using HighscoreService.Application.Options;
using HighscoreService.Domain.Entities;
using HighscoreService.Facade.Dtos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HighscoreService.Screen.Infrastructure.Sync
{
        /// <summary>
        /// Coordinates Hub-priority outbox push, per-GameId 7-day delta pull, LAN peer fallback, and 7-day retention pruning.
        /// </summary>
        /// <param name="scopeFactory">Service scope factory.</param>
        /// <param name="httpClientFactory">HTTP client factory.</param>
        /// <param name="peerDiscovery">UDP LAN peer discovery service.</param>
        /// <param name="options">Screen sync options.</param>
        /// <param name="logger">Logger instance.</param>
        /// <param name="identityStore">Optional zero-touch screen identity store for Hub bearer auth.</param>
        /// <param name="timeProvider">Optional clock abstraction for deterministic backoff and retention timestamps.</param>
        public sealed class HighscoreScreenSyncWorker(
                IServiceScopeFactory scopeFactory,
                IHttpClientFactory httpClientFactory,
                UdpPeerDiscoveryService peerDiscovery,
                IOptions<ScreenSyncOptions> options,
                ILogger<HighscoreScreenSyncWorker> logger,
                ScreenIdentityStore? identityStore = null,
                TimeProvider? timeProvider = null) : BackgroundService
        {
                private const string HUB_SOURCE_ID = "hub";

                private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
                private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
                private readonly UdpPeerDiscoveryService _peerDiscovery = peerDiscovery;
                private readonly ScreenSyncOptions _options = options.Value;
                private readonly ILogger<HighscoreScreenSyncWorker> _logger = logger;
                private readonly ScreenIdentityStore? _identityStore = identityStore;
                private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

                /// <inheritdoc />
                protected override async Task ExecuteAsync(CancellationToken stoppingToken)
                {
                        TimeSpan interval = TimeSpan.FromSeconds(this._options.SyncIntervalSeconds);

                        while (!stoppingToken.IsCancellationRequested)
                        {
                                try
                                {
                                        await this.RunSyncCycleAsync(stoppingToken);
                                }
                                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                                {
                                        break;
                                }
                                catch (Exception ex)
                                {
                                        this._logger.LogError(ex, "Highscore screen sync cycle failed; will retry after interval.");
                                }

                                await Task.Delay(interval, stoppingToken);
                        }
                }

                /// <summary>
                /// Executes one full sync cycle: Hub-first outbox push + delta pull, LAN peer fallback if Hub is
                /// unavailable, and 7-day retention pruning.
                /// </summary>
                /// <param name="cancellationToken">Cancellation token.</param>
                internal async Task RunSyncCycleAsync(CancellationToken cancellationToken)
                {
                        using IServiceScope scope = this._scopeFactory.CreateScope();
                        IScreenSyncStore syncStore = scope.ServiceProvider.GetRequiredService<IScreenSyncStore>();

                        // NON-STANDARD DECISION: Hub-priority sync with automatic LAN peer fallback.
                        // Standard cloud architectures treat the central Hub as a hard dependency.
                        // Pros: Exhibition screens continue sharing live leaderboards even if the internet,
                        // reverse proxy, or central Hub server is offline.
                        // Cons: Eventual consistency during partitions; rankings computed offline are best-effort.
                        bool hubSynced = await this.TrySyncWithHubAsync(syncStore, cancellationToken);
                        if (!hubSynced)
                        {
                                await this.PullFromLanPeersAsync(syncStore, cancellationToken);
                        }

                        DateTimeOffset retentionCutoff = this._timeProvider.GetUtcNow().AddDays(-this._options.RetentionDays);
                        await syncStore.PruneExpiredSyncedEntriesAsync(retentionCutoff, cancellationToken);
                }

                /// <summary>
                /// Attempts to push local outbox entries and pull tombstones/deltas from the central Hub.
                /// </summary>
                /// <param name="syncStore">Screen sync store.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns><see langword="true"/> if Hub sync succeeded; otherwise <see langword="false"/>.</returns>
                private async Task<bool> TrySyncWithHubAsync(
                        IScreenSyncStore syncStore,
                        CancellationToken cancellationToken)
                {
                        if (string.IsNullOrWhiteSpace(this._options.CentralHubBaseUrl))
                        {
                                return false;
                        }

                        string hubBase = this._options.CentralHubBaseUrl.Trim().TrimEnd('/');
                        if (!Uri.TryCreate(hubBase, UriKind.Absolute, out _))
                        {
                                // Guard against malformed config crashing the BackgroundService host; fall back to LAN peers.
                                this._logger.LogWarning("CentralHubBaseUrl '{Url}' is not a valid absolute URI; falling back to LAN peers.", hubBase);
                                return false;
                        }

                        try
                        {
                                string? bearerToken = await this.GetScreenBearerTokenAsync(cancellationToken);
                                if (this._identityStore is not null && string.IsNullOrWhiteSpace(bearerToken))
                                {
                                        this._logger.LogDebug("Screen identity not yet provisioned by ScreenServer; falling back to LAN peers.");
                                        return false;
                                }

                                await this.PushOutboxToHubAsync(syncStore, hubBase, bearerToken, cancellationToken);
                                await this.PullHubTombstonesAsync(syncStore, hubBase, bearerToken, cancellationToken);
                                await this.PullSelectiveDeltasAsync(syncStore, HUB_SOURCE_ID, hubBase, bearerToken, cancellationToken);
                                return true;
                        }
                        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
                        {
                                // Enrollment and approval are owned by ScreenManagerService; fall back to LAN peers until approved.
                                this._logger.LogWarning(
                                        "Central Hub rejected screen token (401) for node '{NodeId}'; approve this screen in ScreenManagerService. Falling back to LAN peers.",
                                        this._options.NodeId);
                                return false;
                        }
                        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                        {
                                this._logger.LogDebug(ex, "Central Hub unreachable; falling back to LAN peers.");
                                return false;
                        }
                }

                private async Task<string?> GetScreenBearerTokenAsync(CancellationToken cancellationToken)
                {
                        // Identity store is optional in socket-free unit tests; in production it supplies 'scr_<id>.<secret>'.
                        if (this._identityStore is null)
                        {
                                return null;
                        }

                        ScreenIdentity? identity = await this._identityStore.TryLoadAsync(cancellationToken);
                        return identity?.ToBearerToken();
                }

                private HttpClient CreateClient(string? bearerToken)
                {
                        HttpClient client = this._httpClientFactory.CreateClient("ScreenSync");
                        if (!string.IsNullOrWhiteSpace(bearerToken))
                        {
                                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
                        }

                        return client;
                }

                private async Task PushOutboxToHubAsync(
                        IScreenSyncStore syncStore,
                        string hubBaseUrl,
                        string? bearerToken,
                        CancellationToken cancellationToken)
                {
                        IReadOnlyList<(HighscoreEntity Entity, long OutboxSequence)> pending =
                                await syncStore.GetPendingOutboxAsync(this._options.SyncBatchSize, cancellationToken);

                        if (pending.Count == 0)
                        {
                                return;
                        }

                        HttpClient client = this.CreateClient(bearerToken);
                        List<HighscoreResult> payload = [.. pending.Select(p => HighscoreResultMapper.ToResult(p.Entity))];

                        using HttpResponseMessage response = await client.PostAsJsonAsync(
                                requestUri: $"{hubBaseUrl}/api/v1/highscores/sync/batch",
                                value: payload,
                                cancellationToken: cancellationToken);

                        response.EnsureSuccessStatusCode();

                        List<(Guid, long)> acked = [.. pending.Select(p => (p.Entity.Id, p.OutboxSequence))];
                        await syncStore.MarkOutboxSyncedAsync(acked, cancellationToken);
                }

                private async Task PullHubTombstonesAsync(
                        IScreenSyncStore syncStore,
                        string hubBaseUrl,
                        string? bearerToken,
                        CancellationToken cancellationToken)
                {
                        HttpClient client = this.CreateClient(bearerToken);
                        long watermark = await syncStore.GetPullWatermarkAsync(HUB_SOURCE_ID, Guid.Empty, cancellationToken);

                        while (!cancellationToken.IsCancellationRequested)
                        {
                                List<TombstonePayload>? tombstones = await client.GetFromJsonAsync<List<TombstonePayload>>(
                                        requestUri: $"{hubBaseUrl}/api/v1/highscores/sync/tombstones?afterSequence={watermark}",
                                        cancellationToken: cancellationToken);

                                if (tombstones is null || tombstones.Count == 0)
                                {
                                        return;
                                }

                                List<GameDeletionTombstone> domainTombstones =
                                [
                                        .. tombstones.Select(t => GameDeletionTombstone.Create(t.GameId, t.DeletedAtUtc, t.SyncSequence))
                                ];

                                await syncStore.ApplyGameDeletionTombstonesAsync(domainTombstones, cancellationToken);
                                long maxSeq = tombstones.Max(t => t.SyncSequence);
                                await syncStore.SavePullWatermarkAsync(HUB_SOURCE_ID, Guid.Empty, maxSeq, cancellationToken);

                                if (tombstones.Count < this._options.SyncBatchSize || maxSeq <= watermark)
                                {
                                        return;
                                }

                                watermark = maxSeq;
                        }
                }

                private async Task PullFromLanPeersAsync(
                        IScreenSyncStore syncStore,
                        CancellationToken cancellationToken)
                {
                        // Screen-to-Screen LAN fallback is intentionally unauthenticated (bearerToken: null) and read-only
                        // (GET /sync/delta only). Screen servers live on an isolated exhibition LAN/VLAN and never exchange
                        // scr_ credentials or accept deletes/tombstones from peers; authoritative deletes come from the Hub.
                        foreach ((string nodeId, string baseUrl) in this.GetFallbackPeers())
                        {
                                try
                                {
                                        await this.PullSelectiveDeltasAsync(
                                                syncStore: syncStore,
                                                sourceNodeId: nodeId,
                                                baseUrl: baseUrl,
                                                bearerToken: null,
                                                cancellationToken: cancellationToken);
                                }
                                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                                {
                                        if (this._logger.IsEnabled(LogLevel.Debug))
                                        {
                                                this._logger.LogDebug(ex, "LAN peer {NodeId} unreachable.", nodeId);
                                        }
                                }
                        }
                }

                private List<(string NodeId, string BaseUrl)> GetFallbackPeers()
                {
                        List<(string NodeId, string BaseUrl)> peers = [];
                        HashSet<string> seenBaseUrls = new(StringComparer.OrdinalIgnoreCase);

                        // Exclude our own advertised URL so static peer lists can be shared across screens.
                        string? selfBaseUrl = string.IsNullOrWhiteSpace(this._options.AdvertisedBaseUrl)
                                ? null
                                : this._options.AdvertisedBaseUrl.Trim().TrimEnd('/');

                        foreach (DiscoveredPeer peer in this._peerDiscovery.GetActivePeers())
                        {
                                string normalizedUrl = peer.ApiBaseUrl.Trim().TrimEnd('/');
                                if (seenBaseUrls.Add(normalizedUrl))
                                {
                                        peers.Add((peer.NodeId, normalizedUrl));
                                }
                        }

                        foreach (string rawUrl in this._options.StaticPeerBaseUrls)
                        {
                                if (string.IsNullOrWhiteSpace(rawUrl))
                                {
                                        continue;
                                }

                                string normalizedUrl = rawUrl.Trim().TrimEnd('/');
                                if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out Uri? uri)
                                        || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                                {
                                        continue;
                                }

                                if (selfBaseUrl is not null && string.Equals(normalizedUrl, selfBaseUrl, StringComparison.OrdinalIgnoreCase))
                                {
                                        continue;
                                }

                                if (seenBaseUrls.Add(normalizedUrl))
                                {
                                        peers.Add(($"static-{uri.Authority}", normalizedUrl));
                                }
                        }

                        return peers;
                }

                private async Task PullSelectiveDeltasAsync(
                        IScreenSyncStore syncStore,
                        string sourceNodeId,
                        string baseUrl,
                        string? bearerToken,
                        CancellationToken cancellationToken)
                {
                        IReadOnlyList<Guid?> targets = this._options.SubscribedGameIds.Count > 0
                                ? this._options.SubscribedGameIds.Select(id => (Guid?)id).ToList()
                                : [null];

                        DateTimeOffset retentionStart = this._timeProvider.GetUtcNow().AddDays(-this._options.RetentionDays);
                        HttpClient client = this.CreateClient(bearerToken);

                        foreach (Guid? gameId in targets)
                        {
                                await this.PullTargetDeltaLoopAsync(
                                        syncStore: syncStore,
                                        client: client,
                                        sourceNodeId: sourceNodeId,
                                        baseUrl: baseUrl,
                                        gameId: gameId,
                                        retentionStart: retentionStart,
                                        cancellationToken: cancellationToken);
                        }
                }

                private async Task PullTargetDeltaLoopAsync(
                        IScreenSyncStore syncStore,
                        HttpClient client,
                        string sourceNodeId,
                        string baseUrl,
                        Guid? gameId,
                        DateTimeOffset retentionStart,
                        CancellationToken cancellationToken)
                {
                        Guid watermarkKey = gameId ?? Guid.Empty;
                        long afterSeq = await syncStore.GetPullWatermarkAsync(sourceNodeId, watermarkKey, cancellationToken);
                        string gameParam = gameId.HasValue ? $"&gameId={gameId.Value}" : string.Empty;

                        while (!cancellationToken.IsCancellationRequested)
                        {
                                string sinceParam = afterSeq == 0 ? $"&sinceUtc={Uri.EscapeDataString(retentionStart.ToString("O"))}" : string.Empty;
                                string url = $"{baseUrl}/api/v1/highscores/sync/delta?afterSequence={afterSeq}&batchSize={this._options.SyncBatchSize}{gameParam}{sinceParam}";

                                List<HighscoreDto>? deltas = await client.GetFromJsonAsync<List<HighscoreDto>>(requestUri: url, cancellationToken: cancellationToken);
                                if (deltas is null || deltas.Count == 0)
                                {
                                        return;
                                }

                                List<HighscoreEntity> entities = [.. deltas.Select(ToEntity)];
                                await syncStore.ApplySyncedBatchAsync(entities, cancellationToken);
                                long maxSeq = deltas.Max(d => d.SyncSequence);
                                await syncStore.SavePullWatermarkAsync(sourceNodeId, watermarkKey, maxSeq, cancellationToken);

                                if (deltas.Count < this._options.SyncBatchSize || maxSeq <= afterSeq)
                                {
                                        return;
                                }

                                afterSeq = maxSeq;
                        }
                }

                private static HighscoreEntity ToEntity(HighscoreDto dto)
                {
                        IReadOnlyList<HighscoreItemThrow>? itemThrows = dto.ItemThrows is { Count: > 0 }
                                ? [.. dto.ItemThrows.Select(selector: item => HighscoreItemThrow.Create(itemId: item.ItemId, correct: item.Correct, wrong: item.Wrong))]
                                : null;

                        HighscoreEntity entity = HighscoreEntity.Create(
                                id: dto.Id,
                                name: dto.Name,
                                age: dto.Age,
                                score: dto.Score,
                                senderMacAddress: dto.SenderMacAddress,
                                gameId: dto.GameId,
                                playedAtUtc: dto.PlayedAtUtc,
                                isTimedOut: dto.IsTimedOut,
                                rankingAtTimeOfScoring: dto.RankingAtTimeOfScoring,
                                itemThrows: itemThrows);

                        if (dto.IsDeleted && dto.DeletedAtUtc.HasValue)
                        {
                                entity.MarkDeleted(dto.DeletedAtUtc.Value);
                        }

                        return entity;
                }
        }
}


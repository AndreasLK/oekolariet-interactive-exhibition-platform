using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using HighscoreService.Application.Interfaces;
using HighscoreService.Application.Models;
using HighscoreService.Application.Options;
using HighscoreService.Domain.Entities;
using HighscoreService.Screen.Infrastructure.Sync;
using HighscoreService.Tests.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HighscoreService.Tests.Screen
{
        /// <summary>
        /// Socket-free unit tests for <see cref="HighscoreScreenSyncWorker"/> Hub-to-LAN fallback behavior.
        /// </summary>
        public sealed class HighscoreScreenSyncWorkerTests
        {
                /// <summary>
                /// Ensures that when the Hub is unreachable, the sync worker pulls deltas from discovered LAN peers.
                /// </summary>
                [Fact]
                public async Task RunSyncCycleAsync_FallsBackToLanPeers_WhenHubIsUnreachable()
                {
                        // Arrange
                        StubScreenSyncStore store = new();
                        ServiceCollection services = new();
                        services.AddScoped<IScreenSyncStore>(_ => store);
                        using ServiceProvider provider = services.BuildServiceProvider();

                        ScreenSyncOptions options = new()
                        {
                                NodeId = "screen-1",
                                CentralHubBaseUrl = "http://hub.offline.local:8080",
                                RetentionDays = 7,
                                SyncBatchSize = 50
                        };

                        UdpPeerDiscoveryService peerDiscovery = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                Options.Create(options),
                                NullLogger<UdpPeerDiscoveryService>.Instance);

                        // Inject a peer heartbeat directly without binding UDP sockets.
                        string heartbeatJson = JsonSerializer.Serialize(new PeerHeartbeat("screen-2", "http://screen-2.local:8080", 5));
                        peerDiscovery.HandleIncomingPacket(Encoding.UTF8.GetBytes(heartbeatJson));

                        Guid gameId = Guid.NewGuid();
                        StubHttpClientFactory httpFactory = new(req =>
                        {
                                // Simulate Hub down while LAN peer returns one missed score.
                                if (req.RequestUri!.Host.Equals("hub.offline.local", StringComparison.OrdinalIgnoreCase))
                                {
                                        throw new HttpRequestException("Hub unreachable");
                                }

                                HighscoreResult peerScore = new(Guid.NewGuid(), "LanPlayer", 10, 250, "AA:BB:CC:DD:EE:02", gameId, DateTimeOffset.UtcNow, 1, false, false, null, 5);
                                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { peerScore }) });
                        });

                        HighscoreScreenSyncWorker sut = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                httpFactory,
                                peerDiscovery,
                                Options.Create(options),
                                NullLogger<HighscoreScreenSyncWorker>.Instance);

                        // Act
                        await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);

                        // Assert
                        HighscoreEntity synced = Assert.Single(store.SyncedEntities);
                        Assert.Equal("LanPlayer", synced.Name);
                        Assert.Equal(5, store.LastWatermark);
                }

                /// <summary>
                /// Ensures that a Hub <c>401 Unauthorized</c> response triggers zero-touch enrollment without crashing.
                /// </summary>
                [Fact]
                public async Task RunSyncCycleAsync_AutoEnrolls_WhenHubReturns401()
                {
                        // Arrange
                        string tempIdentityPath = Path.Combine(Path.GetTempPath(), $"worker-id-{Guid.NewGuid():N}.json");
                        try
                        {
                                StubScreenSyncStore store = new();
                                ServiceCollection services = new();
                                services.AddScoped<IScreenSyncStore>(_ => store);
                                using ServiceProvider provider = services.BuildServiceProvider();

                                ScreenSyncOptions options = new()
                                {
                                        NodeId = "screen-1",
                                        CentralHubBaseUrl = "http://hub.local:8080",
                                        IdentityFilePath = tempIdentityPath,
                                        RetentionDays = 7,
                                        SyncBatchSize = 50
                                };

                                UdpPeerDiscoveryService peerDiscovery = new(
                                        provider.GetRequiredService<IServiceScopeFactory>(),
                                        Options.Create(options),
                                        NullLogger<UdpPeerDiscoveryService>.Instance);

                                bool enrollCalled = false;
                                StubHttpClientFactory httpFactory = new(req =>
                                {
                                        // Simulate 401 on tombstone pull and 201 Created on /api/v1/screens/enroll.
                                        if (req.RequestUri!.AbsolutePath.EndsWith("/screens/enroll", StringComparison.Ordinal))
                                        {
                                                enrollCalled = true;
                                                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created));
                                        }

                                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                                });

                                ScreenIdentityStore identityStore = new(Options.Create(options));
                                HighscoreScreenSyncWorker sut = new(
                                        provider.GetRequiredService<IServiceScopeFactory>(),
                                        httpFactory,
                                        peerDiscovery,
                                        Options.Create(options),
                                        NullLogger<HighscoreScreenSyncWorker>.Instance,
                                        identityStore);

                                // Act
                                await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);

                                // Assert
                                Assert.True(enrollCalled);
                        }
                        finally
                        {
                                if (File.Exists(tempIdentityPath))
                                {
                                        File.Delete(tempIdentityPath);
                                }
                        }
                }

                /// <summary>
                /// Ensures a malformed <see cref="ScreenSyncOptions.CentralHubBaseUrl"/> falls back to LAN peers cleanly.
                /// </summary>
                [Fact]
                public async Task RunSyncCycleAsync_FallsBackToLanPeers_WhenHubUrlIsMalformed()
                {
                        // Arrange
                        StubScreenSyncStore store = new();
                        ServiceCollection services = new();
                        services.AddScoped<IScreenSyncStore>(_ => store);
                        using ServiceProvider provider = services.BuildServiceProvider();

                        ScreenSyncOptions options = new()
                        {
                                NodeId = "screen-1",
                                CentralHubBaseUrl = "not-a-valid-uri",
                                RetentionDays = 7,
                                SyncBatchSize = 50
                        };

                        UdpPeerDiscoveryService peerDiscovery = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                Options.Create(options),
                                NullLogger<UdpPeerDiscoveryService>.Instance);

                        string heartbeatJson = JsonSerializer.Serialize(new PeerHeartbeat("screen-2", "http://screen-2.local:8080", 9));
                        peerDiscovery.HandleIncomingPacket(Encoding.UTF8.GetBytes(heartbeatJson));

                        Guid gameId = Guid.NewGuid();
                        StubHttpClientFactory httpFactory = new(_ =>
                        {
                                HighscoreResult peerScore = new(Guid.NewGuid(), "PeerScore", 12, 500, "AA:BB:CC:DD:EE:02", gameId, DateTimeOffset.UtcNow, 1, false, false, null, 9);
                                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { peerScore }) });
                        });

                        HighscoreScreenSyncWorker sut = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                httpFactory,
                                peerDiscovery,
                                Options.Create(options),
                                NullLogger<HighscoreScreenSyncWorker>.Instance);

                        // Act
                        await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);

                        // Assert
                        HighscoreEntity synced = Assert.Single(store.SyncedEntities);
                        Assert.Equal("PeerScore", synced.Name);
                        Assert.Equal(9, store.LastWatermark);
                }

                /// <summary>
                /// Verifies <see cref="HighscoreScreenSyncWorker"/> logs and survives unexpected payload exceptions without terminating.
                /// </summary>
                [Fact]
                public async Task ExecuteAsync_SurvivesMalformedJsonResponse_WithoutCrashing()
                {
                        // Arrange: Hub returns HTML (200 OK) instead of JSON, triggering JsonException.
                        StubScreenSyncStore store = new();
                        ServiceCollection services = new();
                        services.AddSingleton<IScreenSyncStore>(store);
                        await using ServiceProvider provider = services.BuildServiceProvider();

                        ScreenSyncOptions options = new()
                        {
                                NodeId = "screen-1",
                                CentralHubBaseUrl = "http://hub.local",
                                EnableUdpDiscovery = false,
                                SyncIntervalSeconds = 5
                        };

                        UdpPeerDiscoveryService peerDiscovery = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                Options.Create(options),
                                NullLogger<UdpPeerDiscoveryService>.Instance);

                        StubHttpClientFactory httpFactory = new(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                        {
                                Content = new StringContent("<html>Bad Gateway</html>", Encoding.UTF8, "text/html")
                        }));

                        HighscoreScreenSyncWorker sut = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                httpFactory,
                                peerDiscovery,
                                Options.Create(options),
                                NullLogger<HighscoreScreenSyncWorker>.Instance);

                        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                        cts.CancelAfter(TimeSpan.FromMilliseconds(200));

                        // Act & Assert: StartAsync/ExecuteAsync should complete cleanly on cancellation without throwing JsonException.
                        await sut.StartAsync(cts.Token);
                        await Task.Delay(100, TestContext.Current.CancellationToken);
                        await sut.StopAsync(TestContext.Current.CancellationToken);
                }

                /// <summary>
                /// Verifies repeated 401 responses apply exponential backoff to <c>/api/v1/screens/enroll</c>
                /// instead of hammering the Hub rate limiter on every sync cycle.
                /// </summary>
                [Fact]
                public async Task RunSyncCycleAsync_AppliesExponentialBackoffToEnroll_OnRepeated401s()
                {
                        string tempIdentityPath = Path.Combine(Path.GetTempPath(), $"worker-backoff-{Guid.NewGuid():N}.json");
                        try
                        {
                                StubScreenSyncStore store = new();
                                ServiceCollection services = new();
                                services.AddScoped<IScreenSyncStore>(_ => store);
                                using ServiceProvider provider = services.BuildServiceProvider();

                                ScreenSyncOptions options = new()
                                {
                                        NodeId = "screen-backoff",
                                        CentralHubBaseUrl = "http://hub.local:8080",
                                        IdentityFilePath = tempIdentityPath,
                                        RetentionDays = 7,
                                        SyncBatchSize = 50
                                };

                                UdpPeerDiscoveryService peerDiscovery = new(
                                        provider.GetRequiredService<IServiceScopeFactory>(),
                                        Options.Create(options),
                                        NullLogger<UdpPeerDiscoveryService>.Instance);

                                int enrollCallCount = 0;
                                StubHttpClientFactory httpFactory = new(req =>
                                {
                                        if (req.RequestUri!.AbsolutePath.EndsWith("/screens/enroll", StringComparison.Ordinal))
                                        {
                                                enrollCallCount++;
                                                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
                                        }

                                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                                });

                                FixedTimeProvider clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
                                ScreenIdentityStore identityStore = new(Options.Create(options));
                                HighscoreScreenSyncWorker sut = new(
                                        provider.GetRequiredService<IServiceScopeFactory>(),
                                        httpFactory,
                                        peerDiscovery,
                                        Options.Create(options),
                                        NullLogger<HighscoreScreenSyncWorker>.Instance,
                                        identityStore,
                                        clock);

                                // 1st 401 -> enrolls once and sets 30s backoff.
                                await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);
                                Assert.Equal(1, enrollCallCount);

                                // 2nd 401 after 10s -> skipped due to 30s backoff.
                                clock.Advance(TimeSpan.FromSeconds(10));
                                await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);
                                Assert.Equal(1, enrollCallCount);

                                // 3rd 401 after +25s (total 35s >= 30s) -> enrolls a 2nd time and sets 60s backoff.
                                clock.Advance(TimeSpan.FromSeconds(25));
                                await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);
                                Assert.Equal(2, enrollCallCount);

                                // 4th 401 after +40s (< 60s) -> skipped due to 60s backoff.
                                clock.Advance(TimeSpan.FromSeconds(40));
                                await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);
                                Assert.Equal(2, enrollCallCount);
                        }
                        finally
                        {
                                if (File.Exists(tempIdentityPath))
                                {
                                        File.Delete(tempIdentityPath);
                                }
                        }
                }

                /// <summary>
                /// Ensures that when the Hub is unreachable and no UDP peers are discovered, the sync worker
                /// falls back to <see cref="ScreenSyncOptions.StaticPeerBaseUrls"/> while ignoring self and invalid entries.
                /// </summary>
                [Fact]
                public async Task RunSyncCycleAsync_FallsBackToStaticPeers_WhenHubIsUnreachableAndNoUdpPeersExist()
                {
                        // Arrange
                        StubScreenSyncStore store = new();
                        ServiceCollection services = new();
                        services.AddScoped<IScreenSyncStore>(_ => store);
                        using ServiceProvider provider = services.BuildServiceProvider();

                        ScreenSyncOptions options = new()
                        {
                                NodeId = "screen-1",
                                CentralHubBaseUrl = "http://hub.offline.local:8080",
                                AdvertisedBaseUrl = "http://192.168.10.10:5281",
                                StaticPeerBaseUrls =
                                [
                                        "",
                                        "not-a-valid-url",
                                        "http://192.168.10.10:5281/",
                                        "http://192.168.20.11:5281"
                                ],
                                RetentionDays = 7,
                                SyncBatchSize = 50
                        };

                        UdpPeerDiscoveryService peerDiscovery = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                Options.Create(options),
                                NullLogger<UdpPeerDiscoveryService>.Instance);

                        Guid gameId = Guid.NewGuid();
                        List<string> requestedHosts = [];
                        StubHttpClientFactory httpFactory = new(req =>
                        {
                                requestedHosts.Add(req.RequestUri!.Authority);
                                if (req.RequestUri.Host.Equals("hub.offline.local", StringComparison.OrdinalIgnoreCase))
                                {
                                        throw new HttpRequestException("Hub unreachable");
                                }

                                HighscoreResult peerScore = new(Guid.NewGuid(), "CrossSubnetPlayer", 12, 400, "AA:BB:CC:DD:EE:03", gameId, DateTimeOffset.UtcNow, 1, false, false, null, 9);
                                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { peerScore }) });
                        });

                        HighscoreScreenSyncWorker sut = new(
                                provider.GetRequiredService<IServiceScopeFactory>(),
                                httpFactory,
                                peerDiscovery,
                                Options.Create(options),
                                NullLogger<HighscoreScreenSyncWorker>.Instance);

                        // Act
                        await sut.RunSyncCycleAsync(TestContext.Current.CancellationToken);

                        // Assert
                        HighscoreEntity synced = Assert.Single(store.SyncedEntities);
                        Assert.Equal("CrossSubnetPlayer", synced.Name);
                        Assert.Equal(9, store.LastWatermark);
                        Assert.DoesNotContain("192.168.10.10:5281", requestedHosts);
                        Assert.Contains("192.168.20.11:5281", requestedHosts);
                }
        }
}

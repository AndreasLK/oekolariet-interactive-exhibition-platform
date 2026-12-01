using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Application.Options;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.ValueObjects;
using ScreenManagerService.Infrastructure.BackgroundServices;
using ScreenManagerService.Tests.TestDoubles;

namespace ScreenManagerService.Tests.Infrastructure;

/// <summary>
/// Tests <see cref="ScreenHealthMonitorWorker"/> deterministic offline sweep using <see cref="FixedTimeProvider"/>.
/// </summary>
public sealed class ScreenHealthMonitorWorkerTests
{
        [Fact]
        public async Task SweepOnceAsync_MarksExpiredScreensOffline_AndNotifiesObservers()
        {
                FixedTimeProvider clock = new FixedTimeProvider();
                Guid expiredScreenId = Guid.NewGuid();
                StubRepository repository = new StubRepository(expiredIds: [expiredScreenId]);
                RecordingNotifier notifier = new RecordingNotifier();

                ServiceCollection services = new ServiceCollection();
                services.AddSingleton<IScreenRepository>(implementationInstance: repository);
                services.AddSingleton<IScreenStatusNotifier>(implementationInstance: notifier);
                await using ServiceProvider provider = services.BuildServiceProvider();

                ScreenHealthMonitorWorker worker = new ScreenHealthMonitorWorker(
                        scopeFactory: provider.GetRequiredService<IServiceScopeFactory>(),
                        options: Options.Create(options: new ScreenManagerOptions { HeartbeatTimeoutSeconds = 30 }),
                        timeProvider: clock,
                        logger: NullLogger<ScreenHealthMonitorWorker>.Instance);

                clock.Advance(delta: TimeSpan.FromSeconds(seconds: 35));
                IReadOnlyList<Guid> offlineIds = await worker.SweepOnceAsync(cancellationToken: TestContext.Current.CancellationToken);

                Assert.Single(collection: offlineIds, expected: expiredScreenId);
                Assert.Single(collection: notifier.NotifiedBatches);
                Assert.Equal(expected: clock.GetUtcNow().Subtract(value: TimeSpan.FromSeconds(seconds: 30)), actual: repository.LastCutoffUtc);
        }

        private sealed class RecordingNotifier : IScreenStatusNotifier
        {
                public List<IReadOnlyList<Guid>> NotifiedBatches { get; } = [];

                public Task NotifyScreensOfflineAsync(IReadOnlyList<Guid> screenIds, DateTimeOffset detectedAtUtc, CancellationToken cancellationToken = default)
                {
                        this.NotifiedBatches.Add(item: screenIds);
                        return Task.CompletedTask;
                }
        }

        private sealed class StubRepository(IReadOnlyList<Guid> expiredIds) : IScreenRepository
        {
                public DateTimeOffset LastCutoffUtc { get; private set; }

                public Task<Screen?> FindByIdAsync(Guid screenId, CancellationToken cancellationToken = default) => Task.FromResult<Screen?>(result: null);

                public Task<Screen?> FindByNodeOrMacAsync(string nodeId, string? normalizedMac, CancellationToken cancellationToken = default) => Task.FromResult<Screen?>(result: null);

                public Task<bool> TryAddAsync(Screen screen, CancellationToken cancellationToken = default) => Task.FromResult(result: true);

                public Task<bool> RecordHeartbeatAsync(Guid screenId, string? publicIpAddress, string? localIpAddress, string? reachableBaseUrl, string? appVersion, ScreenSpecs? specs, bool canAcceptChanges, DateTimeOffset utcNow, CancellationToken cancellationToken = default) => Task.FromResult(result: true);

                public Task<IReadOnlyList<Guid>> MarkExpiredScreensOfflineAsync(DateTimeOffset cutoffUtc, DateTimeOffset utcNow, CancellationToken cancellationToken = default)
                {
                        this.LastCutoffUtc = cutoffUtc;
                        return Task.FromResult(result: expiredIds);
                }

                public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
}


using Microsoft.EntityFrameworkCore;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.ValueObjects;
using ScreenManagerService.Infrastructure.Persistence;
using ScreenManagerService.Infrastructure.Repositories;
using ScreenManagerService.Tests.TestDoubles;

namespace ScreenManagerService.Tests.Infrastructure;

/// <summary>
/// SQL Server integration tests verifying migrations, filtered indexes, set-based heartbeats, and atomic command dispatch.
/// </summary>
[Collection(name: MsSqlScreenDatabaseCollection.NAME)]
public sealed class MsSqlScreenRepositoryTests : IAsyncLifetime
{
        private readonly MsSqlScreenDatabaseFixture _fixture;

        /// <summary>
        /// Initializes a new instance of <see cref="MsSqlScreenRepositoryTests"/>.
        /// </summary>
        public MsSqlScreenRepositoryTests(MsSqlScreenDatabaseFixture fixture)
        {
                this._fixture = fixture;
        }

        /// <inheritdoc/>
        public ValueTask InitializeAsync()
        {
                return new ValueTask(task: this._fixture.ResetDatabaseAsync());
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
                return ValueTask.CompletedTask;
        }

        [Fact]
        public async Task FilteredMacIndex_AllowsMultipleNullMacs_AndEnforcesUniqueNonNullMac()
        {
                FixedTimeProvider clock = new FixedTimeProvider();
                await using ScreenManagerDbContext db = this._fixture.CreateDbContext();
                ScreenRepository repo = new ScreenRepository(dbContext: db);

                Screen nullMac1 = Screen.CreatePending(Guid.NewGuid(), "node-1", null, null, null, null, null, null, new string('a', 64), clock.GetUtcNow());
                Screen nullMac2 = Screen.CreatePending(Guid.NewGuid(), "node-2", null, null, null, null, null, null, new string('b', 64), clock.GetUtcNow());
                Screen withMac1 = Screen.CreatePending(Guid.NewGuid(), "node-3", "AA:BB:CC:DD:EE:01", null, null, null, null, null, new string('c', 64), clock.GetUtcNow());
                Screen dupMac = Screen.CreatePending(Guid.NewGuid(), "node-4", "AA:BB:CC:DD:EE:01", null, null, null, null, null, new string('d', 64), clock.GetUtcNow());

                Assert.True(condition: await repo.TryAddAsync(screen: nullMac1, cancellationToken: TestContext.Current.CancellationToken));
                Assert.True(condition: await repo.TryAddAsync(screen: nullMac2, cancellationToken: TestContext.Current.CancellationToken));
                Assert.True(condition: await repo.TryAddAsync(screen: withMac1, cancellationToken: TestContext.Current.CancellationToken));
                Assert.False(condition: await repo.TryAddAsync(screen: dupMac, cancellationToken: TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Heartbeat_CommandDispatch_AndOfflineSweep_ExecuteAtomicallyAgainstMsSql()
        {
                FixedTimeProvider clock = new FixedTimeProvider();
                await using ScreenManagerDbContext db = this._fixture.CreateDbContext();
                ScreenRepository screenRepo = new ScreenRepository(dbContext: db);
                ScreenCommandRepository commandRepo = new ScreenCommandRepository(dbContext: db);

                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "mssql-screen-1",
                        macAddress: "AA:BB:CC:DD:EE:99",
                        name: "Hall 1",
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: null,
                        specs: null,
                        secretHash: new string(c: 'f', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                ScreenCommand cmd = ScreenCommand.Create(
                        screenId: screen.ScreenId,
                        commandType: "UpdateUi",
                        httpMethod: "POST",
                        targetPath: "/api/v1/ui",
                        payloadJson: "{}",
                        headersJson: null,
                        ttlSeconds: 120,
                        utcNow: clock.GetUtcNow());
                await commandRepo.AddAsync(command: cmd, cancellationToken: TestContext.Current.CancellationToken);

                bool heartbeatRecorded = await screenRepo.RecordHeartbeatAsync(
                        screenId: screen.ScreenId,
                        publicIpAddress: "203.0.113.42",
                        localIpAddress: "192.168.10.25",
                        reachableBaseUrl: null,
                        appVersion: "1.2.3",
                        specs: new ScreenSpecs(1920, 1080, "Landscape", "Linux", "1.2.3", null),
                        canAcceptChanges: true,
                        utcNow: clock.GetUtcNow(),
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.True(condition: heartbeatRecorded);

                IReadOnlyList<ScreenCommand> dispatched = await commandRepo.DispatchPendingAsync(
                        screenId: screen.ScreenId,
                        utcNow: clock.GetUtcNow(),
                        dispatchLease: TimeSpan.FromSeconds(seconds: 30),
                        maxCount: 10,
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Single(collection: dispatched);
                Assert.Equal(expected: ScreenCommandStatus.Dispatched, actual: dispatched[0].Status);

                await commandRepo.AcknowledgeBatchAsync(
                        screenId: screen.ScreenId,
                        commandIds: [cmd.CommandId],
                        utcNow: clock.GetUtcNow().AddSeconds(seconds: 2),
                        cancellationToken: TestContext.Current.CancellationToken);

                ScreenCommand? reloadedCmd = await db.ScreenCommands.AsNoTracking()
                        .FirstOrDefaultAsync(predicate: c => c.CommandId == cmd.CommandId, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: ScreenCommandStatus.Acknowledged, actual: reloadedCmd?.Status);

                clock.Advance(delta: TimeSpan.FromSeconds(seconds: 45));
                IReadOnlyList<Guid> offlineIds = await screenRepo.MarkExpiredScreensOfflineAsync(
                        cutoffUtc: clock.GetUtcNow().Subtract(value: TimeSpan.FromSeconds(seconds: 30)),
                        utcNow: clock.GetUtcNow(),
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Single(collection: offlineIds, expected: screen.ScreenId);
        }
}


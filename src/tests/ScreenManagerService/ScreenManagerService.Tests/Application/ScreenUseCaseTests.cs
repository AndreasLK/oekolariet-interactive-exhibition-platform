using Microsoft.Extensions.Options;
using ScreenManagerService.Application.CommandHandlers;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Application.Models;
using ScreenManagerService.Application.Options;
using ScreenManagerService.Application.QueryHandlers;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Domain.ValueObjects;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;
using ScreenManagerService.Infrastructure.Security;
using ScreenManagerService.Tests.TestDoubles;

namespace ScreenManagerService.Tests.Application;

/// <summary>
/// Unit tests for enrollment, token validation, and direct-with-queue-fallback forwarding handlers.
/// </summary>
public sealed class ScreenUseCaseTests
{
        [Fact]
        public async Task Enroll_IsIdempotent_AndNeverLeaksSecretOnRetries()
        {
                InMemoryScreenRepo repo = new InMemoryScreenRepo();
                ScreenSecretHasher hasher = new ScreenSecretHasher();
                FixedTimeProvider clock = new FixedTimeProvider();
                EnrollScreenCommandHandler handler = new EnrollScreenCommandHandler(screenRepository: repo, secretHasher: hasher, timeProvider: clock);

                EnrollScreenRequest first = new EnrollScreenRequest(
                        NodeId: "kiosk-01",
                        MacAddress: "aa-bb-cc-dd-ee-01",
                        Name: "Kiosk 1",
                        Location: "Hall A",
                        LocalIpAddress: "10.0.0.10",
                        ReachableBaseUrl: null,
                        Specs: null);

                ScreenEnrollmentOutcomeDto created = await handler.HandleAsync(command: first, cancellationToken: TestContext.Current.CancellationToken);
                Assert.True(condition: created.IsNewRegistration);
                Assert.NotNull(@object: created.Secret);
                Assert.Equal(expected: "Pending", actual: created.RegistrationStatus);

                ScreenEnrollmentOutcomeDto retry = await handler.HandleAsync(
                        command: first with { Name = "Kiosk 1 Updated" },
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.False(condition: retry.IsNewRegistration);
                Assert.Null(@object: retry.Secret);
                Assert.Equal(expected: created.ScreenId, actual: retry.ScreenId);
        }

        [Fact]
        public async Task DispatchForward_FallsBackToQueueOnTimeout_AndRespectsDirectOnly()
        {
                InMemoryScreenRepo screenRepo = new InMemoryScreenRepo();
                InMemoryCommandRepo commandRepo = new InMemoryCommandRepo();
                FixedTimeProvider clock = new FixedTimeProvider();
                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "kiosk-02",
                        macAddress: null,
                        name: "Kiosk 2",
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: "http://192.168.1.20:8080",
                        specs: null,
                        secretHash: new string(c: 'a', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                StubForwarder forwarder = new StubForwarder(result: new ForwardHttpResult(
                        Succeeded: false,
                        StatusCode: null,
                        ResponseBody: null,
                        FailureReason: "Timed out"));

                DispatchScreenRequestCommandHandler handler = CreateDispatchHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        allowedAssetRepository: new InMemoryAllowedAssetRepo(),
                        requestForwarder: forwarder,
                        timeProvider: clock);

                ForwardResultDto queued = await handler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "Reload",
                                HttpMethod: "POST",
                                TargetPath: "/api/v1/reload",
                                PayloadJson: null,
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectWithQueueFallback),
                                TtlSeconds: 120),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Equal(expected: "Queued", actual: queued.DeliveredVia);
                Assert.NotNull(@object: queued.CommandId);
                Assert.Single(collection: commandRepo.Commands);

                await Assert.ThrowsAsync<DirectForwardFailedException>(testCode: () => handler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "Reload",
                                HttpMethod: "POST",
                                TargetPath: "/api/v1/reload",
                                PayloadJson: null,
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectOnly),
                                TtlSeconds: null),
                        cancellationToken: TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Busy_Screen_Queues_NonForced_DirectWithFallback_And_Defers_Until_Ready_Pulse()
        {
                InMemoryScreenRepo screenRepo = new InMemoryScreenRepo();
                InMemoryCommandRepo commandRepo = new InMemoryCommandRepo();
                FixedTimeProvider clock = new FixedTimeProvider(initialUtcNow: DateTimeOffset.Parse(input: "2026-11-29T12:00:00Z"));

                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "screen-busy",
                        macAddress: null,
                        name: null,
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: "http://10.0.0.50:8080",
                        specs: null,
                        secretHash: new string(c: 'a', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                screen.UpdateReadiness(canAcceptChanges: false, utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                DispatchScreenRequestCommandHandler dispatchHandler = CreateDispatchHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        allowedAssetRepository: new InMemoryAllowedAssetRepo(),
                        requestForwarder: new StubForwarder(result: new ForwardHttpResult(Succeeded: true, StatusCode: 200, ResponseBody: "ok", FailureReason: null)),
                        timeProvider: clock);

                ForwardResultDto result = await dispatchHandler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "UpdateUi",
                                HttpMethod: "POST",
                                TargetPath: "/api/v1/ui",
                                PayloadJson: null,
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectWithQueueFallback),
                                TtlSeconds: null,
                                Force: false),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Equal(expected: "Queued", actual: result.DeliveredVia);

                RecordScreenHeartbeatCommandHandler heartbeatHandler = new RecordScreenHeartbeatCommandHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        options: Options.Create(options: new ScreenManagerOptions()),
                        timeProvider: clock);

                // Busy pulse should NOT drain the non-forced command.
                ScreenHeartbeatResultDto busyPulse = await heartbeatHandler.HandleAsync(
                        command: new RecordScreenHeartbeatRequest(
                                ScreenId: screen.ScreenId,
                                PublicIpAddress: null,
                                LocalIpAddress: null,
                                ReachableBaseUrl: null,
                                AppVersion: null,
                                Specs: null,
                                AcknowledgedCommandIds: null,
                                CanAcceptChanges: false),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Empty(collection: busyPulse.PendingCommands);
                Assert.False(condition: busyPulse.CanAcceptChanges);

                // Ready pulse should drain the waiting command.
                ScreenHeartbeatResultDto readyPulse = await heartbeatHandler.HandleAsync(
                        command: new RecordScreenHeartbeatRequest(
                                ScreenId: screen.ScreenId,
                                PublicIpAddress: null,
                                LocalIpAddress: null,
                                ReachableBaseUrl: null,
                                AppVersion: null,
                                Specs: null,
                                AcknowledgedCommandIds: null,
                                CanAcceptChanges: true),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Single(collection: readyPulse.PendingCommands);
                Assert.True(condition: readyPulse.CanAcceptChanges);
        }

        [Fact]
        public async Task Forced_Command_Bypasses_Busy_Screen_For_Direct_And_Queued_Dispatch()
        {
                InMemoryScreenRepo screenRepo = new InMemoryScreenRepo();
                InMemoryCommandRepo commandRepo = new InMemoryCommandRepo();
                FixedTimeProvider clock = new FixedTimeProvider(initialUtcNow: DateTimeOffset.Parse(input: "2026-11-29T12:00:00Z"));

                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "screen-force",
                        macAddress: null,
                        name: null,
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: "http://10.0.0.51:8080",
                        specs: null,
                        secretHash: new string(c: 'b', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                screen.UpdateReadiness(canAcceptChanges: false, utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                DispatchScreenRequestCommandHandler dispatchHandler = CreateDispatchHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        allowedAssetRepository: new InMemoryAllowedAssetRepo(),
                        requestForwarder: new StubForwarder(result: new ForwardHttpResult(Succeeded: true, StatusCode: 200, ResponseBody: "forced", FailureReason: null)),
                        timeProvider: clock);

                ForwardResultDto directForced = await dispatchHandler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "Reload",
                                HttpMethod: "POST",
                                TargetPath: "/api/v1/reload",
                                PayloadJson: null,
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectOnly),
                                TtlSeconds: null,
                                Force: true),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Equal(expected: "Direct", actual: directForced.DeliveredVia);

                await dispatchHandler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "Reload",
                                HttpMethod: "POST",
                                TargetPath: "/api/v1/reload",
                                PayloadJson: null,
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.QueueOnly),
                                TtlSeconds: null,
                                Force: true),
                        cancellationToken: TestContext.Current.CancellationToken);

                RecordScreenHeartbeatCommandHandler heartbeatHandler = new RecordScreenHeartbeatCommandHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        options: Options.Create(options: new ScreenManagerOptions()),
                        timeProvider: clock);

                ScreenHeartbeatResultDto busyPulse = await heartbeatHandler.HandleAsync(
                        command: new RecordScreenHeartbeatRequest(
                                ScreenId: screen.ScreenId,
                                PublicIpAddress: null,
                                LocalIpAddress: null,
                                ReachableBaseUrl: null,
                                AppVersion: null,
                                Specs: null,
                                AcknowledgedCommandIds: null,
                                CanAcceptChanges: false),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Single(collection: busyPulse.PendingCommands);
                Assert.True(condition: busyPulse.PendingCommands[0].IsForced);
        }

        [Fact]
        public async Task DirectOnly_NonForced_Throws_ScreenBusyException_When_Screen_Busy()
        {
                InMemoryScreenRepo screenRepo = new InMemoryScreenRepo();
                InMemoryCommandRepo commandRepo = new InMemoryCommandRepo();
                FixedTimeProvider clock = new FixedTimeProvider(initialUtcNow: DateTimeOffset.Parse(input: "2026-11-29T12:00:00Z"));

                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "screen-direct-busy",
                        macAddress: null,
                        name: null,
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: "http://10.0.0.52:8080",
                        specs: null,
                        secretHash: new string(c: 'c', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                screen.UpdateReadiness(canAcceptChanges: false, utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                DispatchScreenRequestCommandHandler handler = CreateDispatchHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        allowedAssetRepository: new InMemoryAllowedAssetRepo(),
                        requestForwarder: new StubForwarder(result: new ForwardHttpResult(Succeeded: true, StatusCode: 200, ResponseBody: "ok", FailureReason: null)),
                        timeProvider: clock);

                await Assert.ThrowsAsync<ScreenBusyException>(testCode: () => handler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "Reload",
                                HttpMethod: "POST",
                                TargetPath: "/api/v1/reload",
                                PayloadJson: null,
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectOnly),
                                TtlSeconds: null,
                                Force: false),
                        cancellationToken: TestContext.Current.CancellationToken));
        }

        private sealed class StubForwarder(ForwardHttpResult result) : IScreenRequestForwarder
        {
                public Task<ForwardHttpResult> ForwardAsync(
                        string reachableBaseUrl,
                        string httpMethod,
                        string targetPath,
                        string? payloadJson,
                        IReadOnlyDictionary<string, string>? headers,
                        Guid idempotencyCommandId,
                        CancellationToken cancellationToken = default)
                {
                        return Task.FromResult(result: result);
                }
        }

        private sealed class InMemoryScreenRepo : IScreenRepository
        {
                private readonly List<Screen> _screens = [];

                public Task<Screen?> FindByIdAsync(Guid screenId, CancellationToken cancellationToken = default)
                {
                        return Task.FromResult(result: this._screens.FirstOrDefault(predicate: s => s.ScreenId == screenId));
                }

                public Task<Screen?> FindByNodeOrMacAsync(string nodeId, string? normalizedMac, CancellationToken cancellationToken = default)
                {
                        return Task.FromResult(result: this._screens.FirstOrDefault(predicate: s =>
                                s.NodeId == nodeId || (normalizedMac is not null && s.MacAddress == normalizedMac)));
                }

                public Task<bool> TryAddAsync(Screen screen, CancellationToken cancellationToken = default)
                {
                        this._screens.Add(item: screen);
                        return Task.FromResult(result: true);
                }

                public Task<bool> RecordHeartbeatAsync(
                        Guid screenId,
                        string? publicIpAddress,
                        string? localIpAddress,
                        string? reachableBaseUrl,
                        string? appVersion,
                        ScreenSpecs? specs,
                        bool canAcceptChanges,
                        DateTimeOffset utcNow,
                        CancellationToken cancellationToken = default)
                {
                        Screen? screen = this._screens.FirstOrDefault(predicate: s => s.ScreenId == screenId);
                        if (screen is not null)
                        {
                                screen.UpdateReadiness(canAcceptChanges: canAcceptChanges, utcNow: utcNow);
                        }

                        return Task.FromResult(result: true);
                }

                public Task<IReadOnlyList<Guid>> MarkExpiredScreensOfflineAsync(DateTimeOffset cutoffUtc, DateTimeOffset utcNow, CancellationToken cancellationToken = default)
                {
                        return Task.FromResult<IReadOnlyList<Guid>>(result: []);
                }

                public Task SaveChangesAsync(CancellationToken cancellationToken = default)
                {
                        return Task.CompletedTask;
                }
        }

        private sealed class InMemoryCommandRepo : IScreenCommandRepository
        {
                public List<ScreenCommand> Commands { get; } = [];

                public Task AddAsync(ScreenCommand command, CancellationToken cancellationToken = default)
                {
                        this.Commands.Add(item: command);
                        return Task.CompletedTask;
                }

                public Task<ScreenCommand?> FindByIdAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default)
                {
                        return Task.FromResult(result: this.Commands.FirstOrDefault(predicate: c => c.ScreenId == screenId && c.CommandId == commandId));
                }

                public Task AcknowledgeBatchAsync(Guid screenId, IReadOnlyList<Guid> commandIds, DateTimeOffset utcNow, CancellationToken cancellationToken = default)
                {
                        return Task.CompletedTask;
                }

                public Task<IReadOnlyList<ScreenCommand>> DispatchPendingAsync(
                        Guid screenId,
                        DateTimeOffset utcNow,
                        TimeSpan dispatchLease,
                        int maxCount,
                        bool onlyForcedCommands = false,
                        CancellationToken cancellationToken = default)
                {
                        List<ScreenCommand> matched = this.Commands
                                .Where(predicate: c => c.ScreenId == screenId
                                        && c.Status == ScreenManagerService.Domain.Enums.ScreenCommandStatus.Pending
                                        && (!onlyForcedCommands || c.IsForced))
                                .Take(count: maxCount)
                                .ToList();

                        foreach (ScreenCommand item in matched)
                        {
                                item.MarkDispatched(utcNow: utcNow);
                        }

                        return Task.FromResult<IReadOnlyList<ScreenCommand>>(result: matched);
                }

                public Task SaveChangesAsync(CancellationToken cancellationToken = default)
                {
                        return Task.CompletedTask;
                }
        }

        [Fact]
        public async Task Forward_With_AllowedImageIds_Replaces_Whitelist_And_Null_Preserves_It()
        {
                InMemoryScreenRepo screenRepo = new InMemoryScreenRepo();
                InMemoryCommandRepo commandRepo = new InMemoryCommandRepo();
                InMemoryAllowedAssetRepo assetRepo = new InMemoryAllowedAssetRepo();
                FixedTimeProvider clock = new FixedTimeProvider(initialUtcNow: DateTimeOffset.Parse(input: "2026-11-30T12:00:00Z"));

                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "screen-assets",
                        macAddress: null,
                        name: null,
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: "http://10.0.0.60:8080",
                        specs: null,
                        secretHash: new string(c: 'd', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                DispatchScreenRequestCommandHandler handler = CreateDispatchHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        allowedAssetRepository: assetRepo,
                        requestForwarder: new StubForwarder(result: new ForwardHttpResult(Succeeded: true, StatusCode: 200, ResponseBody: "ok", FailureReason: null)),
                        timeProvider: clock);

                Guid imageA = Guid.NewGuid();
                Guid imageB = Guid.NewGuid();

                await handler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "UpdateUi",
                                HttpMethod: "POST",
                                TargetPath: "/api/ui",
                                PayloadJson: "{}",
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectOnly),
                                TtlSeconds: null,
                                Force: false,
                                AllowedImageIds: [imageA]),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.True(condition: await assetRepo.IsAllowedAsync(screenId: screen.ScreenId, imageId: imageA, cancellationToken: TestContext.Current.CancellationToken));

                // Passing null AllowedImageIds (e.g., Reload) preserves existing whitelist.
                await handler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "Reload",
                                HttpMethod: "POST",
                                TargetPath: "/api/reload",
                                PayloadJson: null,
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectOnly),
                                TtlSeconds: null,
                                Force: false,
                                AllowedImageIds: null),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.True(condition: await assetRepo.IsAllowedAsync(screenId: screen.ScreenId, imageId: imageA, cancellationToken: TestContext.Current.CancellationToken));

                // Publishing new UI with [imageB] revokes imageA and grants imageB.
                await handler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "UpdateUi",
                                HttpMethod: "POST",
                                TargetPath: "/api/ui",
                                PayloadJson: "{}",
                                Headers: null,
                                DeliveryMode: nameof(ForwardDeliveryMode.DirectOnly),
                                TtlSeconds: null,
                                Force: false,
                                AllowedImageIds: [imageB]),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.False(condition: await assetRepo.IsAllowedAsync(screenId: screen.ScreenId, imageId: imageA, cancellationToken: TestContext.Current.CancellationToken));
                Assert.True(condition: await assetRepo.IsAllowedAsync(screenId: screen.ScreenId, imageId: imageB, cancellationToken: TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task StreamScreenAsset_Blocks_Unwhitelisted_And_Revoked_Screens_And_Streams_Allowed_Image()
        {
                InMemoryScreenRepo screenRepo = new InMemoryScreenRepo();
                InMemoryAllowedAssetRepo assetRepo = new InMemoryAllowedAssetRepo();
                StubImageProxy proxy = new StubImageProxy();
                FixedTimeProvider clock = new FixedTimeProvider(initialUtcNow: DateTimeOffset.Parse(input: "2026-11-30T12:00:00Z"));

                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "screen-proxy",
                        macAddress: null,
                        name: null,
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: null,
                        specs: null,
                        secretHash: new string(c: 'e', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                Guid allowedImage = Guid.NewGuid();
                Guid unallowedImage = Guid.NewGuid();
                await assetRepo.ReplaceForScreenAsync(
                        screenId: screen.ScreenId,
                        imageIds: [allowedImage],
                        grantedAtUtc: clock.GetUtcNow(),
                        cancellationToken: TestContext.Current.CancellationToken);

                StreamScreenAssetQueryHandler handler = new StreamScreenAssetQueryHandler(
                        screenRepository: screenRepo,
                        allowedAssetRepository: assetRepo,
                        contentImageProxy: proxy);

                await using ProxiedImageStream stream = await handler.HandleAsync(
                        screenId: screen.ScreenId,
                        imageId: allowedImage,
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: "image/png", actual: stream.ContentType);

                await Assert.ThrowsAsync<ScreenAssetNotAllowedException>(testCode: () => handler.HandleAsync(
                        screenId: screen.ScreenId,
                        imageId: unallowedImage,
                        cancellationToken: TestContext.Current.CancellationToken));

                screen.Revoke(utcNow: clock.GetUtcNow().AddMinutes(minutes: 1));
                await Assert.ThrowsAsync<ScreenNotApprovedException>(testCode: () => handler.HandleAsync(
                        screenId: screen.ScreenId,
                        imageId: allowedImage,
                        cancellationToken: TestContext.Current.CancellationToken));
        }

        private sealed class InMemoryAllowedAssetRepo : IScreenAllowedAssetRepository
        {
                private readonly Dictionary<Guid, HashSet<Guid>> _allowedByScreen = new Dictionary<Guid, HashSet<Guid>>();

                public Task ReplaceForScreenAsync(
                        Guid screenId,
                        IReadOnlyCollection<Guid> imageIds,
                        DateTimeOffset grantedAtUtc,
                        CancellationToken cancellationToken = default)
                {
                        this._allowedByScreen[screenId] = imageIds.Where(predicate: id => id != Guid.Empty).ToHashSet();
                        return Task.CompletedTask;
                }

                public Task<bool> IsAllowedAsync(
                        Guid screenId,
                        Guid imageId,
                        CancellationToken cancellationToken = default)
                {
                        bool allowed = this._allowedByScreen.TryGetValue(key: screenId, value: out HashSet<Guid>? set)
                                && set.Contains(item: imageId);
                        return Task.FromResult(result: allowed);
                }
        }

        private static DispatchScreenRequestCommandHandler CreateDispatchHandler(
                IScreenRepository screenRepository,
                IScreenCommandRepository commandRepository,
                IScreenAllowedAssetRepository allowedAssetRepository,
                IScreenRequestForwarder requestForwarder,
                TimeProvider timeProvider)
        {
                ScreenDirectDispatcher directDispatcher = new ScreenDirectDispatcher(requestForwarder: requestForwarder);
                ScreenCommandEnqueuer commandEnqueuer = new ScreenCommandEnqueuer(
                        commandRepository: commandRepository,
                        options: Options.Create(options: new ScreenManagerOptions()),
                        timeProvider: timeProvider);

                return new DispatchScreenRequestCommandHandler(
                        screenRepository: screenRepository,
                        allowedAssetRepository: allowedAssetRepository,
                        timeProvider: timeProvider,
                        directDispatcher: directDispatcher,
                        commandEnqueuer: commandEnqueuer);
        }

        private sealed class StubImageProxy : IContentImageProxy
        {
                public Task<ProxiedImageStream> OpenImageStreamAsync(
                        Guid imageId,
                        CancellationToken cancellationToken = default)
                {
                        MemoryStream stream = new MemoryStream(buffer: [1, 2, 3, 4]);
                        return Task.FromResult(result: new ProxiedImageStream(content: stream, contentType: "image/png"));
                }
        }

        [Fact]
        public async Task Dispatch_DirectTimeoutFallback_ReusesSameCommandIdAsXCommandId()
        {
                FixedTimeProvider clock = new FixedTimeProvider();
                InMemoryScreenRepo screenRepo = new InMemoryScreenRepo();
                InMemoryCommandRepo commandRepo = new InMemoryCommandRepo();
                InMemoryAllowedAssetRepo assetRepo = new InMemoryAllowedAssetRepo();
                CapturingForwarder forwarder = new CapturingForwarder(result: new ForwardHttpResult(
                        Succeeded: false,
                        StatusCode: null,
                        ResponseBody: null,
                        FailureReason: "Direct forward timed out after 5s."));

                Screen screen = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: "screen-timeout",
                        macAddress: null,
                        name: null,
                        location: null,
                        localIpAddress: null,
                        reachableBaseUrl: "http://192.168.1.50:5000",
                        specs: null,
                        secretHash: new string(c: 'a', count: 64),
                        utcNow: clock.GetUtcNow());
                screen.Approve(utcNow: clock.GetUtcNow());
                await screenRepo.TryAddAsync(screen: screen, cancellationToken: TestContext.Current.CancellationToken);

                DispatchScreenRequestCommandHandler handler = CreateDispatchHandler(
                        screenRepository: screenRepo,
                        commandRepository: commandRepo,
                        allowedAssetRepository: assetRepo,
                        requestForwarder: forwarder,
                        timeProvider: clock);

                ForwardResultDto result = await handler.HandleAsync(
                        command: new DispatchScreenRequest(
                                ScreenId: screen.ScreenId,
                                CommandType: "UpdateUi",
                                HttpMethod: "POST",
                                TargetPath: "/api/screen/packages/deploy-direct",
                                PayloadJson: "{}",
                                Headers: null,
                                DeliveryMode: "DirectWithQueueFallback",
                                TtlSeconds: 120,
                                Force: false),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Equal(expected: "Queued", actual: result.DeliveredVia);
                Assert.NotNull(@object: result.CommandId);
                Assert.Equal(expected: forwarder.LastIdempotencyCommandId, actual: result.CommandId);
        }

        private sealed class CapturingForwarder(ForwardHttpResult result) : IScreenRequestForwarder
        {
                public Guid LastIdempotencyCommandId { get; private set; }

                public Task<ForwardHttpResult> ForwardAsync(
                        string reachableBaseUrl,
                        string httpMethod,
                        string targetPath,
                        string? payloadJson,
                        IReadOnlyDictionary<string, string>? headers,
                        Guid idempotencyCommandId,
                        CancellationToken cancellationToken = default)
                {
                        this.LastIdempotencyCommandId = idempotencyCommandId;
                        return Task.FromResult(result: result);
                }
        }
}


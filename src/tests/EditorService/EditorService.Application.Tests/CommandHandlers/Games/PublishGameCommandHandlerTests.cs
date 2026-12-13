using EditorService.Application.CommandHandlers.Games;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Publishing;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.Games;
using EditorService.Facade.DTOs.Games;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.Games
{
        /// <summary>
        /// Tests that PublishGameCommandHandler publishes the game, sends it to each chosen screen,
        /// keeps going when a screen fails, and remembers what happened on each screen.
        /// The publish rules themselves (lock, content) are tested in the domain tests.
        /// </summary>
        public class PublishGameCommandHandlerTests
        {
                private const string SNAPSHOT_JSON = "{\"game\":\"snapshot\"}";
                private const string PACKAGE_JSON = "{\"implementationJson\":\"packed\"}";
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<IGameSnapshotBuilder> _snapshotBuilder = new();
                private readonly Mock<IPublishBundleResolver> _bundleResolver = new();
                private readonly Mock<IScreenPublisher> _screenPublisher = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly PublishGameCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public PublishGameCommandHandlerTests()
                {
                        // The clock always says NOW, so the lock from GameFactory is still active.
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        // The snapshot format is Infrastructure's job, so every game becomes the same JSON here.
                        this._snapshotBuilder
                                .Setup(expression: builder => builder.BuildAsync(It.IsAny<GameEntity>(), It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: SNAPSHOT_JSON);

                        // Every screen gets the game unless a test chooses something else for one screen.
                        this._screenPublisher
                                .Setup(expression: publisher => publisher.PublishAsync(
                                        It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ScreenPublishOutcome.Delivered);

                        // ContentService packs the snapshot. Here every snapshot becomes the same package.
                        this._bundleResolver
                                .Setup(expression: resolver => resolver.ResolveAsync(It.IsAny<Guid?>(), SNAPSHOT_JSON, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: PACKAGE_JSON);

                        this._handler = new PublishGameCommandHandler(
                                gameRepository: this._repository.Object,
                                snapshotBuilder: this._snapshotBuilder.Object,
                                bundleResolver: this._bundleResolver.Object,
                                screenPublisher: this._screenPublisher.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The game comes back as published.</summary>
                [Fact]
                public async Task HandleAsyncPublishesGame()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        PublishGameCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [Guid.NewGuid()]);

                        // Act
                        PublishResultDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: GameStatus.Published.ToString(), actual: result.Game.Status);
                        Assert.Equal(expected: GameStatus.Published, actual: ready.Game.Status);
                        Assert.NotNull(@object: result.Game.PublishedAt);
                }

                /// <summary>Each chosen screen gets the snapshot JSON once.</summary>
                [Fact]
                public async Task HandleAsyncSendsPackageToEachScreen()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid screenA = Guid.NewGuid();
                        Guid screenB = Guid.NewGuid();
                        PublishGameCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [screenA, screenB]);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        this._screenPublisher.Verify(
                                expression: publisher => publisher.PublishAsync(screenA, PACKAGE_JSON, It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                                times: Times.Once());
                        this._screenPublisher.Verify(
                                expression: publisher => publisher.PublishAsync(screenB, PACKAGE_JSON, It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>The same screen chosen twice only gets the game once.</summary>
                [Fact]
                public async Task HandleAsyncSendsToSameScreenOnlyOnce()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid screen = Guid.NewGuid();
                        PublishGameCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [screen, screen]);

                        // Act
                        PublishResultDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        this._screenPublisher.Verify(
                                expression: publisher => publisher.PublishAsync(screen, It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                                times: Times.Once());
                        Assert.Single(collection: result.Screens);
                }

                /// <summary>A screen that fails does not stop the screens after it.</summary>
                [Fact]
                public async Task HandleAsyncContinuesAfterFailedScreen()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid failingScreen = Guid.NewGuid();
                        Guid nextScreen = Guid.NewGuid();
                        this._screenPublisher
                                .Setup(expression: publisher => publisher.PublishAsync(
                                        failingScreen, It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ScreenPublishOutcome.Failed);

                        PublishGameCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [failingScreen, nextScreen]);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        this._screenPublisher.Verify(
                                expression: publisher => publisher.PublishAsync(nextScreen, It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>Each screen's outcome is returned to the editor and remembered on the game.</summary>
                [Fact]
                public async Task HandleAsyncReturnsAndRecordsOutcomeForEachScreen()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid deliveredScreen = Guid.NewGuid();
                        Guid offlineScreen = Guid.NewGuid();
                        this._screenPublisher
                                .Setup(expression: publisher => publisher.PublishAsync(
                                        offlineScreen, It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ScreenPublishOutcome.Offline);

                        PublishGameCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [deliveredScreen, offlineScreen]);

                        // Act
                        PublishResultDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert: the answer to the editor
                        ScreenPublishResultDto delivered = Assert.Single(collection: result.Screens, predicate: screen => screen.ScreenId == deliveredScreen);
                        ScreenPublishResultDto offline = Assert.Single(collection: result.Screens, predicate: screen => screen.ScreenId == offlineScreen);
                        Assert.Equal(expected: ScreenPublishOutcome.Delivered.ToString(), actual: delivered.Outcome);
                        Assert.Equal(expected: ScreenPublishOutcome.Offline.ToString(), actual: offline.Outcome);

                        // Assert: what the game remembers
                        Assert.Equal(expected: 2, actual: ready.Game.ScreenPublications.Count);
                }

                /// <summary>The game is saved as published before any screen is contacted, and again afterwards.</summary>
                [Fact]
                public async Task HandleAsyncSavesBeforeSendingToScreens()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        // Count the saves, and note the count each time a screen is contacted.
                        int saves = 0;
                        List<int> savesWhenSending = [];

                        this._repository
                                .Setup(expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()))
                                .Callback(action: () => saves++)
                                .Returns(value: Task.CompletedTask);

                        this._screenPublisher
                                .Setup(expression: publisher => publisher.PublishAsync(
                                        It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
                                .Callback(action: () => savesWhenSending.Add(item: saves))
                                .ReturnsAsync(value: ScreenPublishOutcome.Delivered);

                        PublishGameCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [Guid.NewGuid(), Guid.NewGuid()]);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert: every screen was contacted after the first save, and there was one more save at the end
                        Assert.All(collection: savesWhenSending, action: count => Assert.Equal(expected: 1, actual: count));
                        Assert.Equal(expected: 2, actual: saves);
                }

                /// <summary>A game that does not exist gives GameNotFoundException (404). Nothing is sent or saved.</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenGameDoesNotExist()
                {
                        // Arrange
                        Guid unknownId = Guid.NewGuid();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: (GameEntity?)null);

                        PublishGameCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), ActorId: GameFactory.ACTOR, ScreenIds: [Guid.NewGuid()]);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                        this._screenPublisher.Verify(
                                expression: publisher => publisher.PublishAsync(
                                        It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }

                /// <summary>When the domain refuses to publish (no recievers or items), no screen is contacted and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncSendsNothingWhenGameIsNotReady()
                {
                        // Arrange: locked, but no receivers or items
                        GameWithLock notReady = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(notReady.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: notReady.Game);

                        PublishGameCommand command = new(GameId: notReady.Game.Id, LockToken: notReady.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [Guid.NewGuid()]);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<DomainValidationException>(testCode: act);
                        this._screenPublisher.Verify(
                                expression: publisher => publisher.PublishAsync(
                                        It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }

                /// <summary>
                /// If ContentService cannot pack the game, nothing is saved and nothing is sent,
                /// so the game is never marked as published without reaching a screen.
                /// </summary>
                [Fact]
                public async Task HandleAsyncSavesAndSendsNothingWhenPackingFails()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        this._bundleResolver
                                .Setup(expression: resolver => resolver.ResolveAsync(It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                                .ThrowsAsync(exception: new HttpRequestException(message: "ContentService is down."));

                        PublishGameCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR, ScreenIds: [Guid.NewGuid()]);

                        // Act and Assert
                        await Assert.ThrowsAsync<HttpRequestException>(testCode: () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken));

                        this._repository.Verify(expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()), times: Times.Never());
                        this._screenPublisher.Verify(
                                expression: publisher => publisher.PublishAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }
        }
}

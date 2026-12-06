using EditorService.Application.CommandHandlers.Games;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Highscores;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.Games;
using Moq;
using System.Collections.Generic;
using System.Net.Http;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.Games
{
        /// <summary>
        /// Tests that DeleteGameCommandHandler only deletes a game when the domain allows it.
        /// The lock rule itself is tested in the domain tests.
        /// </summary>
        public class DeleteGameCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly DeleteGameCommandHandler _handler;
                private readonly Mock<IHighscoreCleaner> _highscoreCleaner = new();
                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public DeleteGameCommandHandlerTests()
                {
                        // The clock always says NOW, so the lock from GameFactory is still active.
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new DeleteGameCommandHandler(
                                gameRepository: this._repository.Object,
                                highscoreCleaner: this._highscoreCleaner.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The game is deleted and the change is saved, once each.</summary>
                [Fact]
                public async Task HandleAsyncDeletesAndSaves()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        DeleteGameCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        this._repository.Verify(
                                expression: repository => repository.DeleteAsync(locked.Game, It.IsAny<CancellationToken>()),
                                times: Times.Once());
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>A game that does not exist gives GameNotFoundException (404). Nothing is deleted.</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenGameDoesNotExist()
                {
                        // Arrange
                        Guid unknownId = Guid.NewGuid();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: (GameEntity?)null);

                        DeleteGameCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.DeleteAsync(It.IsAny<GameEntity>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }

                /// <summary>A game a colleague is working on (wrong lock token) is never deleted.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotDeleteWhenLockTokenIsWrong()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        DeleteGameCommand command = new(GameId: locked.Game.Id, LockToken: Guid.NewGuid(), ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<EditLockRequiredException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.DeleteAsync(It.IsAny<GameEntity>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                        this._highscoreCleaner.Verify(
                                expression: cleaner => cleaner.DeleteForGameAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }
                /// <summary>
                /// The highscores are removed BEFORE the game. If it were the other way round,
                /// a failure in HighscoreService could leave highscores for a game that no longer exists.
                /// </summary>
                [Fact]
                public async Task HandleAsyncDeletesHighscoresBeforeTheGame()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        // Each call writes its name in this list, so we can see the order afterwards.
                        List<string> calls = new();
                        this._highscoreCleaner
                                .Setup(expression: cleaner => cleaner.DeleteForGameAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .Callback(action: () => calls.Add(item: "highscores"))
                                .Returns(value: Task.CompletedTask);
                        this._repository
                                .Setup(expression: repository => repository.DeleteAsync(locked.Game, It.IsAny<CancellationToken>()))
                                .Callback(action: () => calls.Add(item: "game"))
                                .Returns(value: Task.CompletedTask);

                        DeleteGameCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        List<string> expected = new() { "highscores", "game" };
                        Assert.Equal(expected: expected, actual: calls);
                }

                /// <summary>
                /// When HighscoreService is down, the error goes on (503) and the game is NOT deleted,
                /// so the user can simply try again later.
                /// </summary>
                [Fact]
                public async Task HandleAsyncDoesNotDeleteTheGameWhenHighscoresAreUnavailable()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        this._highscoreCleaner
                                .Setup(expression: cleaner => cleaner.DeleteForGameAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ThrowsAsync(exception: new HighscoresUnavailableException(innerException: new HttpRequestException()));

                        DeleteGameCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<HighscoresUnavailableException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.DeleteAsync(It.IsAny<GameEntity>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }
        }
}

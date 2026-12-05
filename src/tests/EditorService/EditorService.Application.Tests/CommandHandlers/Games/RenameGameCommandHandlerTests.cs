using EditorService.Application.CommandHandlers.Games;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.Games;
using EditorService.Facade.DTOs.Games;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.Games
{
        /// <summary>
        /// Tests that RenameGameCommandHandler finds the game, lets the domain rename it, saves and returns the result.
        /// The rules for the title and the lock are tested in the domain tests.
        /// </summary>
        public class RenameGameCommandHandlerTests
        {
                private const string NEW_TITLE = "Sortér dit affald";

                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly RenameGameCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public RenameGameCommandHandlerTests()
                {
                        // The clock always says NOW, so the lock from GameFactory is still active.
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new RenameGameCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The handler returns the game with its new title.</summary>
                [Fact]
                public async Task HandleAsyncRenamesGame()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        RenameGameCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, Title: NEW_TITLE, ActorId: GameFactory.ACTOR);

                        // Act
                        GameDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: locked.Game.Id, actual: result.Id);
                        Assert.Equal(expected: NEW_TITLE, actual: result.Title);
                }

                /// <summary>The new title is saved, and only once.</summary>
                [Fact]
                public async Task HandleAsyncSavesOnce()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        RenameGameCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, Title: NEW_TITLE, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>A game that does not exist gives GameNotFoundException (404), and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenGameDoesNotExist()
                {
                        // Arrange
                        Guid unknownId = Guid.NewGuid();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: (GameEntity?)null);

                        RenameGameCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), Title: NEW_TITLE, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }

                /// <summary>When the domain refuses (wrong lock token), the handler stops and saves nothing.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenLockTokenIsWrong()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        Guid wrongToken = Guid.NewGuid();
                        RenameGameCommand command = new(GameId: locked.Game.Id, LockToken: wrongToken, Title: NEW_TITLE, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<EditLockRequiredException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }
        }
}

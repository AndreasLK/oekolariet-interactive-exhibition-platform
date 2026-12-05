using EditorService.Application.CommandHandlers.Games;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.Games;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.Games
{
        /// <summary>
        /// Tests that ChangeScreenFormatCommandHandler turns the text into a format, lets the domain change it and saves.
        /// The rules for the format and the lock are tested in the domain tests.
        /// </summary>
        public class ChangeScreenFormatCommandHandlerTests
        {
                private const string PORTRAIT = "Portrait9x16";

                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly ChangeScreenFormatCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public ChangeScreenFormatCommandHandlerTests()
                {
                        // The clock always says NOW, so the lock from GameFactory is still active.
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new ChangeScreenFormatCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The game gets the new format, and it is saved once.</summary>
                [Fact]
                public async Task HandleAsyncChangesFormat()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        ChangeScreenFormatCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, ScreenFormat: PORTRAIT, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: ScreenFormat.Portrait9x16, actual: locked.Game.ScreenFormat);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>Text that is no format gives 400, and the game is never fetched.</summary>
                [Fact]
                public async Task HandleAsyncThrowsForUnknownText()
                {
                        // Arrange
                        ChangeScreenFormatCommand command = new(GameId: Guid.NewGuid(), LockToken: Guid.NewGuid(), ScreenFormat: "Banan", ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<DomainValidationException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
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

                        ChangeScreenFormatCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), ScreenFormat: PORTRAIT, ActorId: GameFactory.ACTOR);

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

                        ChangeScreenFormatCommand command = new(GameId: locked.Game.Id, LockToken: Guid.NewGuid(), ScreenFormat: PORTRAIT, ActorId: GameFactory.ACTOR);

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

using EditorService.Application.CommandHandlers.SortingGames;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.SortingGames;
using Moq;

namespace EditorService.Application.Tests.CommandHandlers.SortingGames
{
        /// <summary>
        /// Tests that ChangeDurationCommandHandler changes how long a round lasts and saves it.
        /// </summary>
        public class ChangeDurationCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly ChangeDurationCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public ChangeDurationCommandHandlerTests()
                {
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new ChangeDurationCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The game gets the new duration, and it is saved once.</summary>
                [Fact]
                public async Task HandleAsyncChangesDuration()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        ChangeDurationCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, DurationSeconds: 120, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: 120, actual: locked.Game.DurationSeconds);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>A duration under the minimum (30 seconds) is refused, and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenDurationIsTooShort()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        ChangeDurationCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, DurationSeconds: 10, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<DomainValidationException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }

                /// <summary>A game that does not exist gives GameNotFoundException (404).</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenGameDoesNotExist()
                {
                        // Arrange
                        Guid unknownId = Guid.NewGuid();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: (SortingGameEntity?)null);

                        ChangeDurationCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), DurationSeconds: 120, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                }
        }
}

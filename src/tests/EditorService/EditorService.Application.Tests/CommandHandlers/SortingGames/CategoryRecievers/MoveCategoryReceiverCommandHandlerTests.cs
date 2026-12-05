using EditorService.Application.CommandHandlers.SortingGames.CategoryRecievers;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.SortingGames.CategoryRecievers;
using Moq;

namespace EditorService.Application.Tests.CommandHandlers.SortingGames.CategoryRecievers
{
        /// <summary>
        /// Tests that MoveCategoryReceiverCommandHandler builds the position, moves the category and saves.
        /// </summary>
        public class MoveCategoryReceiverCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly MoveCategoryReceiverCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public MoveCategoryReceiverCommandHandlerTests()
                {
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new MoveCategoryReceiverCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The category gets the new position in percent, and it is saved once.</summary>
                [Fact]
                public async Task HandleAsyncMovesReceiver()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        CategoryReceiverEntity receiver = ready.Game.CategoryReceivers[0];
                        MoveCategoryReceiverCommand command = new(GameId: ready.Game.Id, CategoryReceiverId: receiver.Id, LockToken: ready.LockToken, X: 25, Y: 75, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: 25, actual: receiver.Position.X);
                        Assert.Equal(expected: 75, actual: receiver.Position.Y);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>A position outside the stage (over 100 %) is refused by Position, and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenPositionIsOutsideStage()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid receiverId = ready.Game.CategoryReceivers[0].Id;
                        MoveCategoryReceiverCommand command = new(GameId: ready.Game.Id, CategoryReceiverId: receiverId, LockToken: ready.LockToken, X: 150, Y: 50, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<DomainValidationException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }

                /// <summary>When the domain refuses (wrong lock token), nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenLockTokenIsWrong()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid receiverId = ready.Game.CategoryReceivers[0].Id;
                        MoveCategoryReceiverCommand command = new(GameId: ready.Game.Id, CategoryReceiverId: receiverId, LockToken: Guid.NewGuid(), X: 25, Y: 75, ActorId: GameFactory.ACTOR);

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

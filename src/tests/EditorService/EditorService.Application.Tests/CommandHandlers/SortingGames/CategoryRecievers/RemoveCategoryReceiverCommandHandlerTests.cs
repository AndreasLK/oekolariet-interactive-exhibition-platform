using EditorService.Application.CommandHandlers.SortingGames.CategoryRecievers;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.SortingGames.CategoryRecievers;
using Moq;

namespace EditorService.Application.Tests.CommandHandlers.SortingGames.CategoryRecievers
{
        /// <summary>
        /// Tests that RemoveCategoryReceiverCommandHandler removes a category, and that its items go with it.
        /// </summary>
        public class RemoveCategoryReceiverCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly RemoveCategoryReceiverCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public RemoveCategoryReceiverCommandHandlerTests()
                {
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new RemoveCategoryReceiverCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>
                /// The category is removed, and so is the item that belongs to it,
                /// so no item points to a category that is gone. Saved once.
                /// </summary>
                [Fact]
                public async Task HandleAsyncRemovesReceiverAndItsItems()
                {
                        // Arrange: one category with one item in it
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid receiverId = ready.Game.CategoryReceivers[0].Id;
                        RemoveCategoryReceiverCommand command = new(GameId: ready.Game.Id, CategoryReceiverId: receiverId, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Empty(collection: ready.Game.CategoryReceivers);
                        Assert.Empty(collection: ready.Game.CategoryItems);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>A category that is not in the game is refused, and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenReceiverDoesNotExist()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        RemoveCategoryReceiverCommand command = new(GameId: ready.Game.Id, CategoryReceiverId: Guid.NewGuid(), LockToken: ready.LockToken, ActorId: GameFactory.ACTOR);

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

                        RemoveCategoryReceiverCommand command = new(GameId: unknownId, CategoryReceiverId: Guid.NewGuid(), LockToken: Guid.NewGuid(), ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                }
        }
}

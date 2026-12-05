using EditorService.Application.CommandHandlers.SortingGames.CategoryItems;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.SortingGames.CategoryItems;
using Moq;

namespace EditorService.Application.Tests.CommandHandlers.SortingGames.CategoryItems
{
        /// <summary>
        /// Tests that RemoveCategoryItemCommandHandler removes one item and leaves its category alone.
        /// </summary>
        public class RemoveCategoryItemCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly RemoveCategoryItemCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public RemoveCategoryItemCommandHandlerTests()
                {
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new RemoveCategoryItemCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The item is removed, the category stays, and it is saved once.</summary>
                [Fact]
                public async Task HandleAsyncRemovesItemButKeepsCategory()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid itemId = ready.Game.CategoryItems[0].Id;
                        RemoveCategoryItemCommand command = new(GameId: ready.Game.Id, CategoryItemId: itemId, LockToken: ready.LockToken, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Empty(collection: ready.Game.CategoryItems);
                        Assert.Single(collection: ready.Game.CategoryReceivers);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>An item that is not in the game is refused, and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenItemDoesNotExist()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        RemoveCategoryItemCommand command = new(GameId: ready.Game.Id, CategoryItemId: Guid.NewGuid(), LockToken: ready.LockToken, ActorId: GameFactory.ACTOR);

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

                        RemoveCategoryItemCommand command = new(GameId: unknownId, CategoryItemId: Guid.NewGuid(), LockToken: Guid.NewGuid(), ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                }
        }
}

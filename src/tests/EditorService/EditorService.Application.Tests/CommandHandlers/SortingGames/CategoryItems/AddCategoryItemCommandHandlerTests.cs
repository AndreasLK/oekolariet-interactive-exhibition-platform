using EditorService.Application.CommandHandlers.SortingGames.CategoryItems;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.SortingGames.CategoryItems;
using EditorService.Facade.DTOs.SortingGames.CategoryItems;
using Moq;

namespace EditorService.Application.Tests.CommandHandlers.SortingGames.CategoryItems
{
        /// <summary>
        /// Tests that AddCategoryItemCommandHandler adds an item to a category through the domain, saves and returns it.
        /// </summary>
        public class AddCategoryItemCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly AddCategoryItemCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public AddCategoryItemCommandHandlerTests()
                {
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new AddCategoryItemCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The new item belongs to the chosen category, comes back with its id, and is saved once.</summary>
                [Fact]
                public async Task HandleAsyncAddsItemToCategory()
                {
                        // Arrange: one category with one item already
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid receiverId = ready.Game.CategoryReceivers[0].Id;
                        AddCategoryItemCommand command = new(GameId: ready.Game.Id, LockToken: ready.LockToken, CategoryReceiverId: receiverId, Name: "Æbleskrog", Explanation: null, ImageId: null, ActorId: GameFactory.ACTOR);

                        // Act
                        CategoryItemDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: "Æbleskrog", actual: result.Name);
                        Assert.Equal(expected: receiverId, actual: result.CategoryReceiverId);
                        Assert.Equal(expected: 2, actual: ready.Game.CategoryItems.Count);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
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

                        AddCategoryItemCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), CategoryReceiverId: Guid.NewGuid(), Name: "Æbleskrog", Explanation: null, ImageId: null, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                }

                /// <summary>When the domain refuses (wrong lock token), nothing is added or saved.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenLockTokenIsWrong()
                {
                        // Arrange
                        GameWithLock ready = GameFactory.CreateReadyToPublish();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(ready.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: ready.Game);

                        Guid receiverId = ready.Game.CategoryReceivers[0].Id;
                        AddCategoryItemCommand command = new(GameId: ready.Game.Id, LockToken: Guid.NewGuid(), CategoryReceiverId: receiverId, Name: "Æbleskrog", Explanation: null, ImageId: null, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<EditLockRequiredException>(testCode: act);
                        Assert.Single(collection: ready.Game.CategoryItems);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }
        }
}

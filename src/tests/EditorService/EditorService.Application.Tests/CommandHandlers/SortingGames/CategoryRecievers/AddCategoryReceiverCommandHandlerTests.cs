using EditorService.Application.CommandHandlers.SortingGames.CategoryRecievers;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.SortingGames.CategoryRecievers;
using EditorService.Facade.DTOs.SortingGames.CategoryRecievers;
using Moq;

namespace EditorService.Application.Tests.CommandHandlers.SortingGames.CategoryRecievers
{
        /// <summary>
        /// Tests that AddCategoryReceiverCommandHandler adds a category through the domain, saves and returns it.
        /// </summary>
        public class AddCategoryReceiverCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly AddCategoryReceiverCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public AddCategoryReceiverCommandHandlerTests()
                {
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new AddCategoryReceiverCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The new category is in the game, comes back with its id, and is saved once.</summary>
                [Fact]
                public async Task HandleAsyncAddsReceiver()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        AddCategoryReceiverCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, Name: "Madaffald", Color: null, ImageId: null, ActorId: GameFactory.ACTOR);

                        // Act
                        CategoryReceiverDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: "Madaffald", actual: result.Name);
                        Assert.Single(collection: locked.Game.CategoryReceivers, predicate: receiver => receiver.Id == result.Id);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>A game that does not exist, or is not a sorting game, gives GameNotFoundException (404).</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenGameDoesNotExist()
                {
                        // Arrange
                        Guid unknownId = Guid.NewGuid();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: (SortingGameEntity?)null);

                        AddCategoryReceiverCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), Name: "Madaffald", Color: null, ImageId: null, ActorId: GameFactory.ACTOR);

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
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        AddCategoryReceiverCommand command = new(GameId: locked.Game.Id, LockToken: Guid.NewGuid(), Name: "Madaffald", Color: null, ImageId: null, ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<EditLockRequiredException>(testCode: act);
                        Assert.Empty(collection: locked.Game.CategoryReceivers);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }
        }
}

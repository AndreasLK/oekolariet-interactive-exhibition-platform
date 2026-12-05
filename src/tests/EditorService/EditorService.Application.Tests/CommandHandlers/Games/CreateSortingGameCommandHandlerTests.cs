using EditorService.Application.CommandHandlers.Games;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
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
        /// Tests that CreateSortingGameCommandHandler creates a draft, adds it, saves and returns it.
        /// The rules for the title are tested in the domain tests.
        /// </summary>
        public class CreateSortingGameCommandHandlerTests
        {
                private const string TITLE = "Sortér dit affald";

                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly CreateSortingGameCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public CreateSortingGameCommandHandlerTests()
                {
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new CreateSortingGameCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The new game comes back as a sorting game in draft, with the given title.</summary>
                [Fact]
                public async Task HandleAsyncReturnsNewDraft()
                {
                        // Arrange
                        CreateSortingGameCommand command = new(Title: TITLE, ActorId: GameFactory.ACTOR);

                        // Act
                        GameDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.NotEqual(expected: Guid.Empty, actual: result.Id);
                        Assert.Equal(expected: TITLE, actual: result.Title);
                        Assert.Equal(expected: GameType.SortingGame.ToString(), actual: result.Type);
                        Assert.Equal(expected: GameStatus.Draft.ToString(), actual: result.Status);
                }

                /// <summary>The game is added to the repository and saved, once each.</summary>
                [Fact]
                public async Task HandleAsyncAddsAndSaves()
                {
                        // Arrange
                        CreateSortingGameCommand command = new(Title: TITLE, ActorId: GameFactory.ACTOR);

                        // Act
                        GameDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert: the game that was added is the one that came back
                        this._repository.Verify(
                                expression: repository => repository.AddAsync(It.Is<GameEntity>(game => game.Id == result.Id), It.IsAny<CancellationToken>()),
                                times: Times.Once());
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>An empty title is refused by the domain, and nothing reaches the database.</summary>
                [Fact]
                public async Task HandleAsyncAddsNothingWhenTitleIsEmpty()
                {
                        // Arrange
                        CreateSortingGameCommand command = new(Title: "   ", ActorId: GameFactory.ACTOR);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<DomainValidationException>(testCode: act);
                        this._repository.Verify(
                                expression: repository => repository.AddAsync(It.IsAny<GameEntity>(), It.IsAny<CancellationToken>()),
                                times: Times.Never());
                }
        }
}

using EditorService.Application.CommandHandlers.Games;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.Games;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.Games
{
        /// <summary>
        /// Tests that UpdateGameTemplateCommandHandler lets the domain change the template and saves.
        /// The rules for the template id and the lock are tested in the domain tests.
        /// </summary>
        public class UpdateGameTemplateCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly UpdateGameTemplateCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public UpdateGameTemplateCommandHandlerTests()
                {
                        // The clock always says NOW, so the lock from GameFactory is still active.
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new UpdateGameTemplateCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>The game gets the chosen template, and it is saved once.</summary>
                [Fact]
                public async Task HandleAsyncChangesTemplate()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        Guid templateId = Guid.NewGuid();
                        UpdateGameTemplateCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken, TemplateId: templateId, ActorId: GameFactory.ACTOR);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: templateId, actual: locked.Game.TemplateId);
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

                        UpdateGameTemplateCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid(), TemplateId: Guid.NewGuid(), ActorId: GameFactory.ACTOR);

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

                        UpdateGameTemplateCommand command = new(GameId: locked.Game.Id, LockToken: Guid.NewGuid(), TemplateId: Guid.NewGuid(), ActorId: GameFactory.ACTOR);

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

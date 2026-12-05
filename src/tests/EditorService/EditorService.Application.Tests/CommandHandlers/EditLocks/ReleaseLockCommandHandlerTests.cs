using EditorService.Application.CommandHandlers.EditLocks;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities;
using EditorService.Facade.Commands.EditLocks;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.EditLocks
{
        /// <summary>
        /// Tests that ReleaseLockCommandHandler gives the lock back, and that a wrong token is harmless.
        /// </summary>
        public class ReleaseLockCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly ReleaseLockCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public ReleaseLockCommandHandlerTests()
                {
                        this._handler = new ReleaseLockCommandHandler(gameRepository: this._repository.Object);
                }

                /// <summary>With the right token the lock is removed and saved, so others can edit the game.</summary>
                [Fact]
                public async Task HandleAsyncReleasesLock()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        ReleaseLockCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Null(@object: locked.Game.EditLock);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>
                /// A wrong or old token does nothing and gives no error, so closing the editor twice is safe.
                /// The colleague who holds the lock keeps it.
                /// </summary>
                [Fact]
                public async Task HandleAsyncKeepsLockWhenTokenIsWrong()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        ReleaseLockCommand command = new(GameId: locked.Game.Id, LockToken: Guid.NewGuid());

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.NotNull(@object: locked.Game.EditLock);
                        Assert.Equal(expected: locked.LockToken, actual: locked.Game.EditLock!.LockToken);
                }

                /// <summary>A game that does not exist gives GameNotFoundException (404).</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenGameDoesNotExist()
                {
                        // Arrange
                        Guid unknownId = Guid.NewGuid();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: (GameEntity?)null);

                        ReleaseLockCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid());

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                }
        }
}

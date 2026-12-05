using EditorService.Application.CommandHandlers.EditLocks;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Common;
using EditorService.Domain.Entities;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.EditLocks;
using EditorService.Facade.DTOs.EditLocks;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.EditLocks
{
        /// <summary>
        /// Tests that AcquireLockCommandHandler gives the employee the lock, saves it and returns the token.
        /// The lock rules themselves are tested in the domain tests.
        /// </summary>
        public class AcquireLockCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly AcquireLockCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public AcquireLockCommandHandlerTests()
                {
                        // The clock always says NOW, so a lock from GameFactory is still active.
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new AcquireLockCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>A free game gives a token that expires after the lock duration, and the lock is saved.</summary>
                [Fact]
                public async Task HandleAsyncReturnsTokenAndExpiry()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateDraft();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: game);

                        AcquireLockCommand command = new(GameId: game.Id, HolderName: "Lise", DeviceName: "PC1");

                        // Act
                        EditLockDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.NotEqual(expected: Guid.Empty, actual: result.LockToken);
                        Assert.Equal(expected: GameFactory.NOW.AddMinutes(minutes: DomainConstants.EDIT_LOCK_DURATION_MINUTES), actual: result.ExpiresAt);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>The same employee on the same device gets the same token back (e.g. after reloading the page).</summary>
                [Fact]
                public async Task HandleAsyncReturnsSameTokenForSameEmployee()
                {
                        // Arrange: GameFactory locks the game as Lise on PC1
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        AcquireLockCommand command = new(GameId: locked.Game.Id, HolderName: "Lise", DeviceName: "PC1");

                        // Act
                        EditLockDto result = await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: locked.LockToken, actual: result.LockToken);
                }

                /// <summary>Another employee gets GameLockedException (423), and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenAnotherEmployeeHoldsLock()
                {
                        // Arrange: GameFactory locks the game as Lise on PC1
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        AcquireLockCommand command = new(GameId: locked.Game.Id, HolderName: "Ole", DeviceName: "PC2");

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameLockedException>(testCode: act);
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
                                .Setup(expression: repository => repository.GetByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: (GameEntity?)null);

                        AcquireLockCommand command = new(GameId: unknownId, HolderName: "Lise", DeviceName: "PC1");

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                }
        }
}

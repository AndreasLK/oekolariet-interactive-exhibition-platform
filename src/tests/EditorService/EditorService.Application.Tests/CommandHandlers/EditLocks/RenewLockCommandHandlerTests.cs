using EditorService.Application.CommandHandlers.EditLocks;
using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Common;
using EditorService.Domain.Entities;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.EditLocks;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.CommandHandlers.EditLocks
{
        /// <summary>
        /// Tests that RenewLockCommandHandler moves the expiry time forward and saves it.
        /// </summary>
        public class RenewLockCommandHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<TimeProvider> _timeProvider = new();
                private readonly RenewLockCommandHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public RenewLockCommandHandlerTests()
                {
                        // The clock says NOW unless a test moves it.
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: GameFactory.NOW);

                        this._handler = new RenewLockCommandHandler(
                                gameRepository: this._repository.Object,
                                timeProvider: this._timeProvider.Object);
                }

                /// <summary>Ten minutes later the lock is renewed: it now expires the full lock time from THEN, and it is saved.</summary>
                [Fact]
                public async Task HandleAsyncMovesExpiryForward()
                {
                        // Arrange: the lock was taken at NOW; the employee is still working ten minutes later
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        DateTimeOffset later = GameFactory.NOW.AddMinutes(minutes: 10);
                        this._timeProvider
                                .Setup(expression: time => time.GetUtcNow())
                                .Returns(value: later);

                        RenewLockCommand command = new(GameId: locked.Game.Id, LockToken: locked.LockToken);

                        // Act
                        await this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: later.AddMinutes(minutes: DomainConstants.EDIT_LOCK_DURATION_MINUTES), actual: locked.Game.EditLock!.ExpiresAt);
                        this._repository.Verify(
                                expression: repository => repository.SaveChangesAsync(It.IsAny<CancellationToken>()),
                                times: Times.Once());
                }

                /// <summary>With a wrong token the domain refuses (409), and nothing is saved.</summary>
                [Fact]
                public async Task HandleAsyncDoesNotSaveWhenLockTokenIsWrong()
                {
                        // Arrange
                        GameWithLock locked = GameFactory.CreateLocked();
                        this._repository
                                .Setup(expression: repository => repository.GetByIdAsync(locked.Game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: locked.Game);

                        RenewLockCommand command = new(GameId: locked.Game.Id, LockToken: Guid.NewGuid());

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<EditLockRequiredException>(testCode: act);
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

                        RenewLockCommand command = new(GameId: unknownId, LockToken: Guid.NewGuid());

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(command: command, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);
                }
        }
}

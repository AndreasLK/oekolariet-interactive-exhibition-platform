using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryRecievers;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.ValueObjects;
using EditorService.Facade.Commands.SortingGames.CategoryRecievers;

namespace EditorService.Application.CommandHandlers.SortingGames.CategoryRecievers
{
        /// <summary>
        /// Moves a category to a new place on the screen.
        /// </summary>
        public sealed class MoveCategoryReceiverCommandHandler : IMoveCategoryReceiverCommandHandler
        {
                private readonly IGameRepository _gameRepository;
                private readonly TimeProvider _timeProvider;

                /// <summary>
                /// Initializes a new instance of the <see cref="MoveCategoryReceiverCommandHandler"/> class.
                /// </summary>
                /// <param name="gameRepository">Gets and saves games.</param>
                /// <param name="timeProvider">Gives the current server time.</param>
                public MoveCategoryReceiverCommandHandler(IGameRepository gameRepository, TimeProvider timeProvider)
                {
                        this._gameRepository = gameRepository;
                        this._timeProvider = timeProvider;
                }

                /// <inheritdoc/>
                public async Task HandleAsync(MoveCategoryReceiverCommand command, CancellationToken cancellationToken)
                {
                        // 1. Get the current time
                        DateTimeOffset now = this._timeProvider.GetUtcNow();

                        // 2. Get the sorting game
                        SortingGameEntity game = await this._gameRepository.GetSortingGameByIdAsync(id: command.GameId, cancellationToken: cancellationToken)
                        ?? throw new GameNotFoundException(gameId: command.GameId);

                        // 3. Build the position and move the category. Position checks the values, the game checks the lock.
                        Position position = new(x: command.X, y: command.Y);
                        game.MoveCategoryReceiver(categoryReceiverId: command.CategoryReceiverId, position: position, lockToken: command.LockToken, actorId: command.ActorId, now: now);

                        // 4. Save the change
                        await this._gameRepository.SaveChangesAsync(cancellationToken: cancellationToken);
                }
        }
}

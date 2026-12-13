using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.CommandHandlers.Games;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities;
using EditorService.Facade.Commands.Games;

namespace EditorService.Application.CommandHandlers.Games
{
        /// <summary>
        /// Sets or clears the optional background image displayed behind a game.
        /// </summary>
        public sealed class ChangeBackgroundImageCommandHandler : IChangeBackgroundImageCommandHandler
        {
                private readonly IGameRepository _gameRepository;
                private readonly TimeProvider _timeProvider;

                /// <summary>
                /// Initializes a new instance of the <see cref="ChangeBackgroundImageCommandHandler"/> class.
                /// </summary>
                /// <param name="gameRepository">Gets and saves games.</param>
                /// <param name="timeProvider">Gives the current server time.</param>
                public ChangeBackgroundImageCommandHandler(IGameRepository gameRepository, TimeProvider timeProvider)
                {
                        this._gameRepository = gameRepository;
                        this._timeProvider = timeProvider;
                }

                /// <inheritdoc />
                public async Task HandleAsync(ChangeBackgroundImageCommand command, CancellationToken cancellationToken)
                {
                        DateTimeOffset now = this._timeProvider.GetUtcNow();

                        GameEntity game = await this._gameRepository.GetByIdAsync(id: command.GameId, cancellationToken: cancellationToken)
                                ?? throw new GameNotFoundException(gameId: command.GameId);

                        game.ChangeBackgroundImage(
                                backgroundImageId: command.BackgroundImageId,
                                lockToken: command.LockToken,
                                actorId: command.ActorId,
                                now: now);

                        await this._gameRepository.SaveChangesAsync(cancellationToken: cancellationToken);
                }
        }
}

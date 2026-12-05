using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.CommandHandlers.Games;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;
using EditorService.Facade.Commands.Games;

namespace EditorService.Application.CommandHandlers.Games
{
        /// <summary>
        /// Changes the shape of the screen a game is made for.
        /// </summary>
        public sealed class ChangeScreenFormatCommandHandler : IChangeScreenFormatCommandHandler
        {
                private readonly IGameRepository _gameRepository;
                private readonly TimeProvider _timeProvider;

                /// <summary>
                /// Initializes a new instance of the <see cref="ChangeScreenFormatCommandHandler"/> class.
                /// </summary>
                /// <param name="gameRepository">Gets and saves games.</param>
                /// <param name="timeProvider">Gives the current server time.</param>
                public ChangeScreenFormatCommandHandler(IGameRepository gameRepository, TimeProvider timeProvider)
                {
                        this._gameRepository = gameRepository;
                        this._timeProvider = timeProvider;
                }

                /// <inheritdoc/>
                public async Task HandleAsync(ChangeScreenFormatCommand command, CancellationToken cancellationToken)
                {
                        // 1. Get the current time
                        DateTimeOffset now = this._timeProvider.GetUtcNow();

                        // 2. Turn the text into a format. Text that is no format at all gives 400.
                        //    A number like "99" passes here, but the domain refuses it in step 4.
                        if (!Enum.TryParse(value: command.ScreenFormat, ignoreCase: false, result: out ScreenFormat screenFormat))
                        {
                                throw new DomainValidationException(message: $"'{command.ScreenFormat}' is not a screen format.");
                        }

                        // 3. Get the game, or stop with 404 if it does not exist
                        GameEntity game = await this._gameRepository.GetByIdAsync(id: command.GameId, cancellationToken: cancellationToken)
                                ?? throw new GameNotFoundException(gameId: command.GameId);

                        // 4. Change the format. The domain checks the lock and that the format is known.
                        game.ChangeScreenFormat(screenFormat: screenFormat, lockToken: command.LockToken, actorId: command.ActorId, now: now);

                        // 5. Save the change. EF Core already tracks the game.
                        await this._gameRepository.SaveChangesAsync(cancellationToken: cancellationToken);
                }
        }
}

using EditorService.Facade.Commands.Games;

namespace EditorService.Application.Interfaces.CommandHandlers.Games
{
        /// <summary>
        /// Changes the shape of the screen a game is made for.
        /// </summary>
        public interface IChangeScreenFormatCommandHandler
        {
                /// <summary>
                /// Changes the screen format and saves it.
                /// </summary>
                /// <param name="command">The game, the lock token, the new format and who changes it.</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns>A task that completes when the format is saved.</returns>
                public Task HandleAsync(ChangeScreenFormatCommand command, CancellationToken cancellationToken);
        }
}

using EditorService.Facade.Commands.Games;

namespace EditorService.Application.Interfaces.CommandHandlers.Games
{
        /// <summary>
        /// Sets or clears the optional background image on a game.
        /// </summary>
        public interface IChangeBackgroundImageCommandHandler
        {
                /// <summary>
                /// Applies the requested background image change after verifying the edit lock.
                /// </summary>
                /// <param name="command">The game, lock token, optional background image ID, and actor.</param>
                /// <param name="cancellationToken">Cancels the operation.</param>
                public Task HandleAsync(ChangeBackgroundImageCommand command, CancellationToken cancellationToken);
        }
}

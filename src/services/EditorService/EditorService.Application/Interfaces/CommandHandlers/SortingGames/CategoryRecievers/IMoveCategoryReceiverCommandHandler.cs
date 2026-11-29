using EditorService.Facade.Commands.SortingGames.CategoryRecievers;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryRecievers
{
        /// <summary>
        /// Moves a category to a new place on the screen.
        /// </summary>
        public interface IMoveCategoryReceiverCommandHandler
        {
                /// <summary>
                /// Moves the category and saves the game.
                /// </summary>
                /// <param name="command">The game, the category, the lock token, the new position and who changes it.</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns>A task that completes when the change is saved.</returns>
                public Task HandleAsync(MoveCategoryReceiverCommand command, CancellationToken cancellationToken);
        }
}

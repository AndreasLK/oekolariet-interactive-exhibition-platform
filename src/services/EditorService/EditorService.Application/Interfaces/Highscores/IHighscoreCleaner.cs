using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.Highscores
{
        /// <summary>
        /// Removes the highscores of a game when the game is deleted.
        /// The application layer only knows WHAT happens; Infrastructure decides HOW (e.g. HTTP to HighscoreService).
        /// </summary>
        public interface IHighscoreCleaner
        {
                /// <summary>
                /// Removes all highscores for one game. HighscoreService keeps the rows (soft delete),
                /// so nothing is lost from its database.
                /// </summary>
                /// <param name="gameId">The game being deleted.</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <exception cref="Exceptions.HighscoresUnavailableException">HighscoreService could not be reached.</exception>
                public Task DeleteForGameAsync(Guid gameId, CancellationToken cancellationToken);
        }
}

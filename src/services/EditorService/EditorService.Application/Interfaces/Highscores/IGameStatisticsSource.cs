using EditorService.Facade.DTOs.Statistics;
using EditorService.Facade.Queries.Games;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.Highscores
{
        /// <summary>
        /// Gets how the visitors played a game.
        /// The application layer only knows WHAT it gets; Infrastructure decides HOW (e.g. HTTP to HighscoreService).
        /// </summary>
        public interface IGameStatisticsSource
        {
                /// <summary>
                /// Gets the play numbers for one game, limited by the filters in the query.
                /// </summary>
                /// <param name="query">The game and the filters (time and age).</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns>The play numbers. A game nobody has played gives zeros, not an error.</returns>
                /// <exception cref="Exceptions.HighscoresUnavailableException">HighscoreService could not be reached.</exception>
                public Task<PlayStatisticsDto> GetForGameAsync(GetGameStatisticsQuery query, CancellationToken cancellationToken);
        }
}

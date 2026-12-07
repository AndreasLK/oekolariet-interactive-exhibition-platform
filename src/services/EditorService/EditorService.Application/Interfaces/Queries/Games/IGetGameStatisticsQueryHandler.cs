using EditorService.Facade.DTOs.Statistics;
using EditorService.Facade.Queries.Games;

namespace EditorService.Application.Interfaces.QueryHandlers.Games
{
        /// <summary>
        /// Gets everything the statistics page shows for one game.
        /// </summary>
        public interface IGetGameStatisticsQueryHandler
        {
                /// <summary>
                /// Combines the game from the editor's own database with the play numbers from HighscoreService.
                /// </summary>
                /// <param name="query">The game and the filters (time and age).</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns>The game, its difficulty and the play numbers.</returns>
                public Task<GameStatisticsDto> HandleAsync(GetGameStatisticsQuery query, CancellationToken cancellationToken);
        }
}

using HighscoreService.Application.Models;

namespace HighscoreService.Application.Interfaces.Queries
{
        /// <summary>
        /// Handles single-game numeric analytics queries for EditorService and authorized clients.
        /// </summary>
        public interface IGameAnalyticsQueryHandler
        {
                /// <summary>
                /// Computes strictly numeric statistics for a single game over the requested period and age filter.
                /// </summary>
                /// <param name="query">Single-game analytics query parameters.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>Aggregated numeric <see cref="GameAnalyticsReport"/>.</returns>
                public Task<GameAnalyticsReport> HandleAsync(
                        GameAnalyticsQuery query,
                        CancellationToken cancellationToken);
        }
}


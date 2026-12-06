using HighscoreService.Application.Models;

namespace HighscoreService.Application.Interfaces.Queries
{
        /// <summary>
        /// Computes dynamic Top-N scoreboard inclusion and miss percentages for a game.
        /// </summary>
        public interface ITopRankSummaryQueryHandler
        {
                /// <summary>
                /// Computes counts and percentages for plays inside vs outside Top <c>N</c>, plus 1st place.
                /// </summary>
                /// <param name="query">Query parameters specifying the game, cutoff <c>TopN</c>, and filters.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>The computed <see cref="TopRankSummaryReport"/>.</returns>
                public Task<TopRankSummaryReport> HandleAsync(
                        TopRankSummaryQuery query,
                        CancellationToken cancellationToken);
        }
}


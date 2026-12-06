using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using HighscoreService.Sdk.Models.Statistics.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;

namespace HighscoreService.Sdk.Client
{
        /// <summary>
        /// Typed HTTP client contract for consuming Highscore Service from games, kiosks, and admin dashboards.
        /// </summary>
        public interface IHighscoreServiceClient
        {
                /// <summary>
                /// Records a new highscore or abandoned-round statistic entry.
                /// </summary>
                /// <param name="request">The submission payload.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>The recorded highscore response.</returns>
                public Task<HighscoreResponse> RecordAsync(
                        RecordHighscoreRequest request,
                        CancellationToken cancellationToken = default);

                /// <summary>
                /// Queries highscores using a specification payload.
                /// </summary>
                /// <param name="query">The specification query.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>A paged list of matching highscores.</returns>
                public Task<PagedHighscoreResponse> QueryAsync(
                        HighscoreQueryRequest query,
                        CancellationToken cancellationToken = default);

                /// <summary>
                /// Retrieves a detailed statistics report matching the query filters.
                /// </summary>
                /// <param name="query">The filter specification.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>The aggregated statistics report.</returns>
                public Task<HighscoreStatisticsResponse> GetStatisticsAsync(
                        HighscoreQueryRequest query,
                        CancellationToken cancellationToken = default);

                /// <summary>
                /// Retrieves strictly numeric per-game analytics for <paramref name="gameId"/>.
                /// </summary>
                /// <param name="gameId">Identifier of the game to analyze.</param>
                /// <param name="query">Period, age, and theoretical max-score parameters.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>The aggregated single-game numeric analytics response.</returns>
                public Task<GameAnalyticsResponse> GetGameAnalyticsAsync(
                        Guid gameId,
                        GameAnalyticsQueryRequest query,
                        CancellationToken cancellationToken = default);

                /// <summary>
                /// Retrieves dynamic Top-N scoreboard inclusion and miss percentages for <paramref name="gameId"/>.
                /// </summary>
                /// <param name="gameId">Identifier of the game to evaluate.</param>
                /// <param name="topN">Customizable scoreboard cutoff (e.g. 5, 10, 20).</param>
                /// <param name="query">Optional period and age filters.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>The dynamic Top-N scoreboard summary response.</returns>
                public Task<TopRankSummaryResponse> GetTopRankSummaryAsync(
                        Guid gameId,
                        int topN,
                        TopRankSummaryQueryRequest? query = null,
                        CancellationToken cancellationToken = default);

                /// <summary>
                /// Soft-deletes a single highscore entry by identifier.
                /// </summary>
                /// <param name="id">The highscore identifier.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                public Task DeleteByIdAsync(
                        Guid id,
                        CancellationToken cancellationToken = default);

                /// <summary>
                /// Soft-deletes all highscore entries for a deleted EditorService game.
                /// </summary>
                /// <param name="gameId">The deleted game identifier.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                public Task DeleteByGameIdAsync(
                        Guid gameId,
                        CancellationToken cancellationToken = default);
        }
}


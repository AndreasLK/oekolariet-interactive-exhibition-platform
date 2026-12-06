using HighscoreService.Application.Models;
using HighscoreService.Domain.Entities;
using HighscoreService.Domain.Specifications;

namespace HighscoreService.Application.Interfaces
{
        /// <summary>
        /// Hub-only persistence contract for retrieving full-history entries for statistics aggregation.
        /// </summary>
        public interface IHubStatisticsStore
        {
                /// <summary>
                /// Retrieves all non-deleted entries matching a specification for statistics aggregation.
                /// </summary>
                /// <param name="specification">Filter specification.</param>
                /// <param name="utcNow">Current UTC timestamp for relative windows.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>All matching entities.</returns>
                public Task<IReadOnlyList<HighscoreEntity>> GetAllForStatisticsAsync(
                        HighscoreSpecification specification,
                        DateTimeOffset utcNow,
                        CancellationToken cancellationToken);

                /// <summary>
                /// Retrieves PII-free per-play projections for single-game analytics aggregation.
                /// </summary>
                /// <param name="specification">Filter specification.</param>
                /// <param name="utcNow">Current UTC timestamp for relative windows.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>Matching play analytics projections.</returns>
                public Task<IReadOnlyList<GamePlayAnalyticsProjection>> GetGamePlayAnalyticsAsync(
                        HighscoreSpecification specification,
                        DateTimeOffset utcNow,
                        CancellationToken cancellationToken);

                /// <summary>
                /// Retrieves only the stored rolling ranks for plays matching <paramref name="specification"/>.
                /// </summary>
                /// <param name="specification">Filter specification.</param>
                /// <param name="utcNow">Current UTC timestamp for relative windows.</param>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>Nullable ranking values recorded at scoring time.</returns>
                public Task<IReadOnlyList<int?>> GetGameRankingsAsync(
                        HighscoreSpecification specification,
                        DateTimeOffset utcNow,
                        CancellationToken cancellationToken);
        }
}


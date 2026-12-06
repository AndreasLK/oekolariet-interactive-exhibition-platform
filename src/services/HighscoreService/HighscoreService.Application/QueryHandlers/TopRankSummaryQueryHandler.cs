using HighscoreService.Application.Interfaces;
using HighscoreService.Application.Interfaces.Queries;
using HighscoreService.Application.Models;
using HighscoreService.Domain.Common;
using HighscoreService.Domain.Exceptions;
using HighscoreService.Domain.Specifications;

namespace HighscoreService.Application.QueryHandlers
{
        /// <summary>
        /// Validates and executes dynamic Top-N scoreboard percentage queries for EditorService.
        /// </summary>
        /// <remarks>
        /// NON-STANDARD DECISION: Exposed as a dedicated parameterized query (<c>/statistics/top/{topN}</c>)
        /// rather than hardcoding extra cutoffs into <see cref="GameAnalyticsReport"/>.
        /// Gain: Lets game editors evaluate any scoreboard size (Top 5, Top 10, Top 20) to tune difficulty.
        /// Loss: Requires a second lightweight rank-only query when both full game analytics and custom Top-N are needed.
        /// </remarks>
        /// <param name="statisticsStore">Hub statistics store.</param>
        /// <param name="timeProvider">Server clock provider.</param>
        public sealed class TopRankSummaryQueryHandler(
                IHubStatisticsStore statisticsStore,
                TimeProvider timeProvider) : ITopRankSummaryQueryHandler
        {
                private const double PERCENT_MULTIPLIER = 100.0;
                private const int FIRST_PLACE_RANK = 1;
                private const int ROUND_DECIMALS = 2;

                private readonly IHubStatisticsStore _statisticsStore = statisticsStore;
                private readonly TimeProvider _timeProvider = timeProvider;

                /// <inheritdoc />
                public async Task<TopRankSummaryReport> HandleAsync(
                        TopRankSummaryQuery query,
                        CancellationToken cancellationToken)
                {
                        ValidateQuery(query: query);

                        HighscoreSpecification specification = new()
                        {
                                GameId = query.GameId,
                                FromUtc = query.FromUtc,
                                ToUtc = query.ToUtc,
                                MinAge = query.MinAge,
                                MaxAge = query.MaxAge,
                                IncludeUnnamed = true,
                                IncludeTimedOut = true,
                                IncludeDeleted = false
                        };

                        IReadOnlyList<int?> rankings = await this._statisticsStore.GetGameRankingsAsync(
                                specification: specification,
                                utcNow: this._timeProvider.GetUtcNow(),
                                cancellationToken: cancellationToken);

                        int totalPlays = rankings.Count;
                        int withinTopNCount = rankings.Count(predicate: rank => rank.HasValue && rank.Value <= query.TopN);
                        int outsideTopNCount = totalPlays - withinTopNCount;
                        int firstPlaceCount = rankings.Count(predicate: rank => rank.HasValue && rank.Value == FIRST_PLACE_RANK);

                        return new TopRankSummaryReport(
                                GameId: query.GameId,
                                TopN: query.TopN,
                                FromUtc: query.FromUtc,
                                ToUtc: query.ToUtc,
                                MinAge: query.MinAge,
                                MaxAge: query.MaxAge,
                                TotalPlays: totalPlays,
                                WithinTopNCount: withinTopNCount,
                                WithinTopNPercent: CalculatePercent(part: withinTopNCount, total: totalPlays),
                                OutsideTopNCount: outsideTopNCount,
                                OutsideTopNPercent: CalculatePercent(part: outsideTopNCount, total: totalPlays),
                                FirstPlaceCount: firstPlaceCount,
                                FirstPlacePercent: CalculatePercent(part: firstPlaceCount, total: totalPlays));
                }

                private static void ValidateQuery(TopRankSummaryQuery query)
                {
                        if (query.GameId == Guid.Empty)
                        {
                                throw new DomainValidationException(message: "GameId cannot be empty.");
                        }

                        if (query.TopN < FIRST_PLACE_RANK)
                        {
                                throw new DomainValidationException(message: "TopN must be at least 1.");
                        }

                        if (query.FromUtc.HasValue && query.ToUtc.HasValue && query.FromUtc.Value > query.ToUtc.Value)
                        {
                                throw new DomainValidationException(message: "FromUtc cannot be later than ToUtc.");
                        }

                        if (query.MinAge.HasValue && (query.MinAge.Value < DomainConstants.MIN_PLAYER_AGE || query.MinAge.Value > DomainConstants.MAX_PLAYER_AGE))
                        {
                                throw new DomainValidationException(
                                        message: $"MinAge must be between {DomainConstants.MIN_PLAYER_AGE} and {DomainConstants.MAX_PLAYER_AGE}.");
                        }

                        if (query.MaxAge.HasValue && (query.MaxAge.Value < DomainConstants.MIN_PLAYER_AGE || query.MaxAge.Value > DomainConstants.MAX_PLAYER_AGE))
                        {
                                throw new DomainValidationException(
                                        message: $"MaxAge must be between {DomainConstants.MIN_PLAYER_AGE} and {DomainConstants.MAX_PLAYER_AGE}.");
                        }

                        if (query.MinAge.HasValue && query.MaxAge.HasValue && query.MinAge.Value > query.MaxAge.Value)
                        {
                                throw new DomainValidationException(message: "MinAge cannot exceed MaxAge.");
                        }
                }

                private static double CalculatePercent(int part, int total)
                {
                        return total == 0
                                ? 0.0
                                : Math.Round(value: (part * PERCENT_MULTIPLIER) / total, digits: ROUND_DECIMALS);
                }
        }
}


using HighscoreService.Application.Interfaces;
using HighscoreService.Application.Interfaces.Queries;
using HighscoreService.Application.Models;
using HighscoreService.Application.UseCases;
using HighscoreService.Domain.Common;
using HighscoreService.Domain.Exceptions;
using HighscoreService.Domain.Specifications;

namespace HighscoreService.Application.QueryHandlers
{
        /// <summary>
        /// Validates and executes per-game numeric analytics queries against the Hub store.
        /// </summary>
        /// <remarks>
        /// WHY: Requests a PII-free projection (<see cref="GamePlayAnalyticsProjection"/>) directly from SQL Server
        /// so player names and device MAC addresses never leave the database for analytics endpoints.
        /// </remarks>
        /// <param name="statisticsStore">Hub statistics store.</param>
        /// <param name="timeProvider">Server clock provider.</param>
        public sealed class GameAnalyticsQueryHandler(
                IHubStatisticsStore statisticsStore,
                TimeProvider timeProvider) : IGameAnalyticsQueryHandler
        {
                private readonly IHubStatisticsStore _statisticsStore = statisticsStore;
                private readonly TimeProvider _timeProvider = timeProvider;

                /// <inheritdoc />
                public async Task<GameAnalyticsReport> HandleAsync(
                        GameAnalyticsQuery query,
                        CancellationToken cancellationToken)
                {
                        ValidateQuery(query: query);

                        // Include unnamed and timed-out plays for complete exhibition analytics while excluding deleted entries.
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

                        IReadOnlyList<GamePlayAnalyticsProjection> plays = await this._statisticsStore.GetGamePlayAnalyticsAsync(
                                specification: specification,
                                utcNow: this._timeProvider.GetUtcNow(),
                                cancellationToken: cancellationToken);

                        return GameAnalyticsCalculator.BuildReport(
                                query: query,
                                plays: plays);
                }

                private static void ValidateQuery(GameAnalyticsQuery query)
                {
                        if (query.GameId == Guid.Empty)
                        {
                                throw new DomainValidationException(message: "GameId cannot be empty.");
                        }

                        if (query.MaxScore <= 0)
                        {
                                throw new DomainValidationException(message: "MaxScore must be greater than 0.");
                        }

                        if (query.FromUtc.HasValue && query.ToUtc.HasValue && query.FromUtc.Value > query.ToUtc.Value)
                        {
                                throw new DomainValidationException(message: "FromUtc cannot be later than ToUtc.");
                        }

                        ValidateAgeRange(minAge: query.MinAge, maxAge: query.MaxAge);
                }

                private static void ValidateAgeRange(int? minAge, int? maxAge)
                {
                        if (minAge.HasValue && (minAge.Value < DomainConstants.MIN_PLAYER_AGE || minAge.Value > DomainConstants.MAX_PLAYER_AGE))
                        {
                                throw new DomainValidationException(
                                        message: $"MinAge must be between {DomainConstants.MIN_PLAYER_AGE} and {DomainConstants.MAX_PLAYER_AGE}.");
                        }

                        if (maxAge.HasValue && (maxAge.Value < DomainConstants.MIN_PLAYER_AGE || maxAge.Value > DomainConstants.MAX_PLAYER_AGE))
                        {
                                throw new DomainValidationException(
                                        message: $"MaxAge must be between {DomainConstants.MIN_PLAYER_AGE} and {DomainConstants.MAX_PLAYER_AGE}.");
                        }

                        if (minAge.HasValue && maxAge.HasValue && minAge.Value > maxAge.Value)
                        {
                                throw new DomainValidationException(message: "MinAge cannot exceed MaxAge.");
                        }
                }
        }
}


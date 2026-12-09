using HighscoreService.Application.Common;
using HighscoreService.Application.Interfaces;
using HighscoreService.Application.Models;
using HighscoreService.Domain.Entities;
using HighscoreService.Domain.Specifications;
using HighscoreService.Hub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HighscoreService.Hub.Infrastructure.Repositories
{
        /// <summary>
        /// Hub implementation of <see cref="IHubStatisticsStore"/> retrieving full-history entries.
        /// </summary>
        /// <param name="dbContext">The Hub database context.</param>
        public sealed class HubStatisticsStore(HubHighscoreDbContext dbContext) : IHubStatisticsStore
        {
                private readonly HubHighscoreDbContext _dbContext = dbContext;

                /// <inheritdoc />
                public async Task<IReadOnlyList<HighscoreEntity>> GetAllForStatisticsAsync(
                        HighscoreSpecification specification,
                        DateTimeOffset utcNow,
                        CancellationToken cancellationToken)
                {
                        // Apply specification filters without tracking so full-history aggregation stays lightweight.
                        IQueryable<HighscoreEntity> filtered = HighscoreQueryFilter.Apply(
                                query: this._dbContext.Highscores.AsNoTracking(),
                                specification: specification,
                                utcNow: utcNow);

                        return await filtered.ToListAsync(cancellationToken);
                }

                /// <inheritdoc />
                public async Task<IReadOnlyList<GamePlayAnalyticsProjection>> GetGamePlayAnalyticsAsync(
                        HighscoreSpecification specification,
                        DateTimeOffset utcNow,
                        CancellationToken cancellationToken)
                {
                        // Project strictly numeric/analytics fields so player names and MAC addresses never leave SQL Server.
                        IQueryable<HighscoreEntity> filtered = HighscoreQueryFilter.Apply(
                                query: this._dbContext.Highscores.AsNoTracking(),
                                specification: specification,
                                utcNow: utcNow);

                        return await filtered
                                .Select(e => new GamePlayAnalyticsProjection(
                                        e.Score,
                                        e.Age,
                                        e.RankingAtTimeOfScoring,
                                        e.ItemThrows))
                                .ToListAsync(cancellationToken);
                }

                /// <inheritdoc />
                public async Task<IReadOnlyList<int?>> GetGameRankingsAsync(
                        HighscoreSpecification specification,
                        DateTimeOffset utcNow,
                        CancellationToken cancellationToken)
                {
                        // Project only the integer rank column for dynamic Top-X summary calculations.
                        IQueryable<HighscoreEntity> filtered = HighscoreQueryFilter.Apply(
                                query: this._dbContext.Highscores.AsNoTracking(),
                                specification: specification,
                                utcNow: utcNow);

                        return await filtered
                                .Select(e => e.RankingAtTimeOfScoring)
                                .ToListAsync(cancellationToken);
                }
        }
}


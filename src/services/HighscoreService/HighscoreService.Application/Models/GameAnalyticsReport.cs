namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Strictly numeric, PII-free aggregated analytics report for a single game.
        /// </summary>
        public sealed record GameAnalyticsReport(
                Guid GameId,
                DateTimeOffset? FromUtc,
                DateTimeOffset? ToUtc,
                int? MinAge,
                int? MaxAge,
                int MaxScore,
                int TotalPlays,
                int Top10Count,
                double Top10Percent,
                int FirstPlaceCount,
                double FirstPlacePercent,
                int MaxScoreCount,
                double MaxScorePercent,
                double AverageScore,
                int BelowZeroCount,
                int AboveMaxScoreCount,
                IReadOnlyList<ScoreIntervalBucket> ScoreDistribution,
                IReadOnlyList<ItemThrowStatistics> ItemStatistics,
                IReadOnlyList<AgeGroupAnalytics> AgeGroups);
}


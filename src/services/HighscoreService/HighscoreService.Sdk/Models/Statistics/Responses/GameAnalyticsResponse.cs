namespace HighscoreService.Sdk.Models.Statistics.Responses
{
        /// <summary>
        /// Strictly numeric, PII-free single-game analytics response returned by <c>GET /api/v1/highscores/games/{gameId}/statistics</c>.
        /// </summary>
        public sealed record GameAnalyticsResponse(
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
                IReadOnlyList<ScoreIntervalBucketResponse> ScoreDistribution,
                IReadOnlyList<ItemThrowStatisticsResponse> ItemStatistics,
                IReadOnlyList<AgeGroupAnalyticsResponse> AgeGroups);
}


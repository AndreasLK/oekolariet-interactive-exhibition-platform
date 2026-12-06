namespace HighscoreService.Sdk.Models.Statistics.Responses
{
        /// <summary>
        /// Aggregated single-game metrics for a single player age group.
        /// </summary>
        public sealed record AgeGroupAnalyticsResponse(
                string BracketLabel,
                int? MinAge,
                int? MaxAge,
                int PlayCount,
                double AverageScore,
                double Top10Percent,
                double FirstPlacePercent,
                double MaxScorePercent);
}


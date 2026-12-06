namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Aggregated game performance metrics for a single player age bracket.
        /// </summary>
        /// <param name="BracketLabel">Display label of the age group (e.g. <c>"7-12"</c>, <c>"Unknown"</c>).</param>
        /// <param name="MinAge">Inclusive lower age bound, or null for unknown age.</param>
        /// <param name="MaxAge">Inclusive upper age bound, or null for unknown age.</param>
        /// <param name="PlayCount">Number of plays in this age group.</param>
        /// <param name="AverageScore">Mean score across plays in this age group.</param>
        /// <param name="Top10Percent">Percentage of plays in this age group ranked in the top 10.</param>
        /// <param name="FirstPlacePercent">Percentage of plays in this age group ranked 1st place.</param>
        /// <param name="MaxScorePercent">Percentage of plays in this age group achieving <c>Score == MaxScore</c>.</param>
        public sealed record AgeGroupAnalytics(
                string BracketLabel,
                int? MinAge,
                int? MaxAge,
                int PlayCount,
                double AverageScore,
                double Top10Percent,
                double FirstPlacePercent,
                double MaxScorePercent);
}


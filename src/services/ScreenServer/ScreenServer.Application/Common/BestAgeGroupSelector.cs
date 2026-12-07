namespace ScreenServer.Application.Common;

using HighscoreService.Sdk.Models.Statistics.Responses;

/// <summary>
/// Selects the top-performing player age group from single-game analytics results.
/// </summary>
public static class BestAgeGroupSelector
{
        /// <summary>
        /// Selects the <see cref="AgeGroupAnalyticsResponse.BracketLabel"/> of the age group with the highest
        /// <see cref="AgeGroupAnalyticsResponse.AverageScore"/> among known age brackets that have at least one play.
        /// </summary>
        /// <param name="ageGroups">Age-group analytics buckets returned by Highscore Service.</param>
        /// <returns>
        /// The winning bracket label, or <see cref="string.Empty"/> when no known age bracket has recorded plays.
        /// </returns>
        public static string SelectBestBracketLabel(IReadOnlyList<AgeGroupAnalyticsResponse>? ageGroups)
        {
                if (ageGroups is null || ageGroups.Count == 0)
                {
                        return string.Empty;
                }

                // Exclude empty buckets and the "Unknown" (un-aged) bucket so only real age groups can win.
                AgeGroupAnalyticsResponse? best = ageGroups
                        .Where(predicate: static group => group.PlayCount > 0 && (group.MinAge.HasValue || group.MaxAge.HasValue))
                        .OrderByDescending(keySelector: static group => group.AverageScore)
                        .ThenByDescending(keySelector: static group => group.PlayCount)
                        .ThenBy(keySelector: static group => group.BracketLabel, comparer: StringComparer.Ordinal)
                        .FirstOrDefault();

                return best?.BracketLabel ?? string.Empty;
        }
}


using System;

namespace EditorService.Sdk.Statistics.Responses
{
        /// <summary>
        /// How one age group did in a game.
        /// </summary>
        /// <param name="Label">The name of the age group, e.g. "10-12".</param>
        /// <param name="MinAge">The youngest age in the group, or null if there is no lower limit.</param>
        /// <param name="MaxAge">The oldest age in the group, or null if there is no upper limit.</param>
        /// <param name="TotalPlays">How many times the group played the game.</param>
        /// <param name="AverageScore">The group's average score.</param>
        public sealed record AgeGroupStatisticsResponse(string Label, int? MinAge, int? MaxAge, int TotalPlays, double AverageScore);
}

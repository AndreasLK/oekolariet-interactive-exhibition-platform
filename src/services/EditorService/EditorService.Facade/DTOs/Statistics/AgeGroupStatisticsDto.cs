using System;

namespace EditorService.Facade.DTOs.Statistics
{
        /// <summary>
        /// How one age group did in a game, e.g. "10-12 år".
        /// </summary>
        public sealed record AgeGroupStatisticsDto
        {
                /// <summary>Gets the name of the age group, as HighscoreService names it.</summary>
                public required string Label { get; init; }

                /// <summary>Gets the youngest age in the group, or null if the group has no lower limit.</summary>
                public required int? MinAge { get; init; }

                /// <summary>Gets the oldest age in the group, or null if the group has no upper limit.</summary>
                public required int? MaxAge { get; init; }

                /// <summary>Gets how many times the group played the game.</summary>
                public required int TotalPlays { get; init; }

                /// <summary>Gets the group's average score.</summary>
                public required double AverageScore { get; init; }

                /// <summary>Gets how many percent of the group's plays made it into the top 10.</summary>
                public required double Top10Percent { get; init; }

                /// <summary>Gets how many percent of the group's plays took first place.</summary>
                public required double FirstPlacePercent { get; init; }

                /// <summary>Gets how many percent of the group's plays reached the max score.</summary>
                public required double MaxScorePercent { get; init; }
        }
}

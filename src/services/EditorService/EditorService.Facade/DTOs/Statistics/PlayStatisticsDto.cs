using System;
using System.Collections.Generic;

namespace EditorService.Facade.DTOs.Statistics
{
        /// <summary>
        /// How the visitors played a game: the numbers from HighscoreService.
        /// </summary>
        public sealed record PlayStatisticsDto
        {
                /// <summary>Gets how many times the game was played.</summary>
                public required int TotalPlays { get; init; }

                /// <summary>Gets the average score. May be below zero.</summary>
                public required double AverageScore { get; init; }

                /// <summary>Gets how many plays reached the max score.</summary>
                public required int MaxScoreCount { get; init; }

                /// <summary>Gets how many percent of the plays reached the max score.</summary>
                public required double MaxScorePercent { get; init; }

                /// <summary>Gets how many plays made it into the top 10.</summary>
                public required int Top10Count { get; init; }

                /// <summary>Gets how many percent of the plays made it into the top 10.</summary>
                public required double Top10Percent { get; init; }

                /// <summary>Gets how many plays took first place.</summary>
                public required int FirstPlaceCount { get; init; }

                /// <summary>Gets how many percent of the plays took first place.</summary>
                public required double FirstPlacePercent { get; init; }

                /// <summary>Gets the score distribution: 10 intervals from 0 to the max score.</summary>
                public required IReadOnlyList<ScoreIntervalDto> ScoreDistribution { get; init; }

                /// <summary>Gets how each item was sorted, hardest first.</summary>
                public required IReadOnlyList<ItemStatisticsDto> Items { get; init; }

                /// <summary>Gets the numbers for each age group.</summary>
                public required IReadOnlyList<AgeGroupStatisticsDto> AgeGroups { get; init; }
        }
}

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

                /// <summary>Gets the middle score: half the players got less, half got more.</summary>
                public required double MedianScore { get; init; }

                /// <summary>Gets the best score any visitor got.</summary>
                public required int BestScore { get; init; }

                /// <summary>Gets how many percent of the plays took first place on the highscore list.</summary>
                public required double Top1RatePercent { get; init; }

                /// <summary>Gets how many percent of the plays made it into the top 10.</summary>
                public required double Top10RatePercent { get; init; }

                /// <summary>Gets the numbers for each age group.</summary>
                public required IReadOnlyList<AgeGroupStatisticsDto> AgeGroups { get; init; }
        }
}

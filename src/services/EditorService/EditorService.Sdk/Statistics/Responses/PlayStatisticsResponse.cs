using System;
using System.Collections.Generic;

namespace EditorService.Sdk.Statistics.Responses
{
        /// <summary>
        /// How the visitors played a game.
        /// </summary>
        /// <param name="TotalPlays">How many times the game was played.</param>
        /// <param name="AverageScore">The average score. May be below zero.</param>
        /// <param name="MedianScore">The middle score: half got less, half got more.</param>
        /// <param name="BestScore">The best score any visitor got.</param>
        /// <param name="Top1RatePercent">How many percent of the plays took first place.</param>
        /// <param name="Top10RatePercent">How many percent of the plays made it into the top 10.</param>
        /// <param name="AgeGroups">The numbers for each age group.</param>
        public sealed record PlayStatisticsResponse(
                int TotalPlays,
                double AverageScore,
                double MedianScore,
                int BestScore,
                double Top1RatePercent,
                double Top10RatePercent,
                IReadOnlyList<AgeGroupStatisticsResponse> AgeGroups);
}

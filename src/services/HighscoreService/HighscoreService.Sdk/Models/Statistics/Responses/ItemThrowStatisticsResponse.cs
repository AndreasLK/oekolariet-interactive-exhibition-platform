namespace HighscoreService.Sdk.Models.Statistics.Responses
{
        /// <summary>
        /// Aggregated throw counts and wrong-throw percentage for a single waste/category item.
        /// </summary>
        public sealed record ItemThrowStatisticsResponse(
                Guid ItemId,
                int CorrectTotal,
                int WrongTotal,
                double WrongPercent);
}


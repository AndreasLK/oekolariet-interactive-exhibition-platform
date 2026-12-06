namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Aggregated throw accuracy statistics for a single waste/category item across filtered plays.
        /// </summary>
        /// <param name="ItemId">Identifier of the waste/category item.</param>
        /// <param name="CorrectTotal">Total correct throw count across all filtered plays.</param>
        /// <param name="WrongTotal">Total wrong throw count across all filtered plays.</param>
        /// <param name="WrongPercent">Percentage of wrong throws: <c>WrongTotal / (CorrectTotal + WrongTotal) * 100</c>.</param>
        public sealed record ItemThrowStatistics(
                Guid ItemId,
                int CorrectTotal,
                int WrongTotal,
                double WrongPercent);
}


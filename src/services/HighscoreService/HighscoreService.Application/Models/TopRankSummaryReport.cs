namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Dynamic Top-N scoreboard breakdown for difficulty and placement analytics without hardcoded cutoffs.
        /// </summary>
        public sealed record TopRankSummaryReport(
                Guid GameId,
                int TopN,
                DateTimeOffset? FromUtc,
                DateTimeOffset? ToUtc,
                int? MinAge,
                int? MaxAge,
                int TotalPlays,
                int WithinTopNCount,
                double WithinTopNPercent,
                int OutsideTopNCount,
                double OutsideTopNPercent,
                int FirstPlaceCount,
                double FirstPlacePercent);
}


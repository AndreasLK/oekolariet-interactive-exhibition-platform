namespace HighscoreService.Sdk.Models.Statistics.Responses
{
        /// <summary>
        /// Dynamic Top-N scoreboard summary returned by <c>GET /api/v1/highscores/games/{gameId}/statistics/top/{topN}</c>.
        /// </summary>
        public sealed record TopRankSummaryResponse(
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


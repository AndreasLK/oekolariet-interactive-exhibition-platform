namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Query parameters for computing per-game exhibition statistics.
        /// </summary>
        /// <param name="GameId">Identifier of the game to analyze.</param>
        /// <param name="FromUtc">Optional inclusive lower bound on play timestamp (UTC).</param>
        /// <param name="ToUtc">Optional inclusive upper bound on play timestamp (UTC).</param>
        /// <param name="MinAge">Optional inclusive minimum player age filter.</param>
        /// <param name="MaxAge">Optional inclusive maximum player age filter.</param>
        /// <param name="MaxScore">Theoretical maximum score for the game, supplied by EditorService.</param>
        public sealed record GameAnalyticsQuery(
                Guid GameId,
                DateTimeOffset? FromUtc,
                DateTimeOffset? ToUtc,
                int? MinAge,
                int? MaxAge,
                int MaxScore);
}


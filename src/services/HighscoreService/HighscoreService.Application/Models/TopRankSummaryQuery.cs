namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Query parameters for computing dynamic Top-N scoreboard inclusion and miss percentages.
        /// </summary>
        /// <param name="GameId">Identifier of the game to evaluate.</param>
        /// <param name="TopN">Customizable scoreboard cutoff (e.g. 5, 10, 20).</param>
        /// <param name="FromUtc">Optional inclusive UTC lower bound on play timestamps.</param>
        /// <param name="ToUtc">Optional inclusive UTC upper bound on play timestamps.</param>
        /// <param name="MinAge">Optional inclusive minimum player age.</param>
        /// <param name="MaxAge">Optional inclusive maximum player age.</param>
        public sealed record TopRankSummaryQuery(
                Guid GameId,
                int TopN,
                DateTimeOffset? FromUtc,
                DateTimeOffset? ToUtc,
                int? MinAge,
                int? MaxAge);
}


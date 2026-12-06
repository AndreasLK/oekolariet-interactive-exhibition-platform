using Microsoft.AspNetCore.Mvc;

namespace HighscoreService.Hub.Api.Endpoints.Statistics
{
        /// <summary>
        /// Query-string binding contract for <c>GET /api/v1/highscores/games/{gameId}/statistics</c>.
        /// </summary>
        public sealed class GameAnalyticsQueryParameters
        {
                /// <summary>
                /// Gets or sets the optional inclusive UTC lower bound on play timestamps.
                /// </summary>
                [FromQuery(Name = "from")]
                public DateTimeOffset? From { get; init; }

                /// <summary>
                /// Gets or sets the optional inclusive UTC upper bound on play timestamps.
                /// </summary>
                [FromQuery(Name = "to")]
                public DateTimeOffset? To { get; init; }

                /// <summary>
                /// Gets or sets the optional inclusive minimum player age filter.
                /// </summary>
                [FromQuery(Name = "minAge")]
                public int? MinAge { get; init; }

                /// <summary>
                /// Gets or sets the optional inclusive maximum player age filter.
                /// </summary>
                [FromQuery(Name = "maxAge")]
                public int? MaxAge { get; init; }

                /// <summary>
                /// Gets or sets the theoretical maximum score for the game, supplied by EditorService.
                /// </summary>
                [FromQuery(Name = "maxScore")]
                public int? MaxScore { get; init; }
        }
}


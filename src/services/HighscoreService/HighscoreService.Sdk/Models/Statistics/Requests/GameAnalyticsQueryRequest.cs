namespace HighscoreService.Sdk.Models.Statistics.Requests
{
        /// <summary>
        /// Query parameters for <c>GET /api/v1/highscores/games/{gameId}/statistics</c>.
        /// </summary>
        public sealed record GameAnalyticsQueryRequest(
                DateTimeOffset? From = null,
                DateTimeOffset? To = null,
                int? MinAge = null,
                int? MaxAge = null,
                int MaxScore = 100);
}


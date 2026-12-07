using System;

namespace EditorService.Facade.Queries.Games
{
        /// <summary>
        /// Asks for the statistics of one game. All filters are optional; leaving one out means "no limit".
        /// </summary>
        /// <param name="GameId">The game to show statistics for.</param>
        /// <param name="FromUtc">Only plays from this time.</param>
        /// <param name="ToUtc">Only plays up to this time.</param>
        /// <param name="MinAge">Only players this age or older.</param>
        /// <param name="MaxAge">Only players this age or younger.</param>
        public sealed record GetGameStatisticsQuery(Guid GameId, DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, int? MinAge, int? MaxAge);
}

using System;

namespace EditorService.Sdk.Statistics.Responses
{
        /// <summary>
        /// Everything the statistics page shows for one game.
        /// </summary>
        /// <param name="GameId">The game.</param>
        /// <param name="Title">The title of the game.</param>
        /// <param name="Status">"Draft" or "Published".</param>
        /// <param name="MaxScore">The highest score a player can get.</param>
        /// <param name="Difficulty">"NotEnoughData", "TooHard", "Fitting" or "TooEasy".</param>
        /// <param name="Plays">How the visitors played the game.</param>
        public sealed record GameStatisticsResponse(
                Guid GameId,
                string Title,
                string Status,
                int MaxScore,
                string Difficulty,
                PlayStatisticsResponse Plays);
}

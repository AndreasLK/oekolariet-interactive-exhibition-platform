using System;

namespace EditorService.Facade.DTOs.Statistics
{
        /// <summary>
        /// Everything the statistics page shows for one game: the game itself, how hard it is, and how it was played.
        /// </summary>
        public sealed record GameStatisticsDto
        {
                /// <summary>Gets the unique identifier of the game.</summary>
                public required Guid GameId { get; init; }

                /// <summary>Gets the title of the game.</summary>
                public required string Title { get; init; }

                /// <summary>Gets the status of the game, e.g. "Published".</summary>
                public required string Status { get; init; }

                /// <summary>Gets the highest score a player can get.</summary>
                public required int MaxScore { get; init; }

                /// <summary>Gets how hard the game is, e.g. "Fitting". Facade has no Domain reference, so it is a string.</summary>
                public required string Difficulty { get; init; }

                /// <summary>Gets the numbers from HighscoreService.</summary>
                public required PlayStatisticsDto Plays { get; init; }
        }
}

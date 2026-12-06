using HighscoreService.Facade.Dtos;

namespace HighscoreService.Facade.Commands
{
        /// <summary>
        /// Command to record a new highscore or abandoned-round entry.
        /// </summary>
        /// <param name="Id">Optional client-generated UUIDv7 for idempotent retries.</param>
        /// <param name="Name">Optional player display name.</param>
        /// <param name="Age">Optional player age.</param>
        /// <param name="Score">Achieved score (may be negative).</param>
        /// <param name="SenderMacAddress">MAC address of the originating exhibition device.</param>
        /// <param name="GameId">Identifier of the game that was played.</param>
        /// <param name="PlayedAtUtc">Optional UTC timestamp when the round finished.</param>
        /// <param name="IsTimedOut">Whether the round timed out before completion.</param>
        /// <param name="ItemThrows">Optional list of per-item throw counts recorded in the round.</param>
        /// <param name="RollingWindowHours">Optional per-game rolling window length in hours for computing rank at scoring time.</param>
        public sealed record RecordHighscoreCommand(
                Guid? Id,
                string? Name,
                int? Age,
                int Score,
                string SenderMacAddress,
                Guid GameId,
                DateTimeOffset? PlayedAtUtc,
                bool IsTimedOut,
                IReadOnlyList<ItemThrowDto>? ItemThrows = null,
                int? RollingWindowHours = null);
}


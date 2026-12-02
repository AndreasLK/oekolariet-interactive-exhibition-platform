using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.Commands.SortingGames
{
        /// <summary>Changes how long one round of a sorting game lasts.</summary>
        /// <param name="GameId">The sorting game.</param>
        /// <param name="LockToken">The edit lock token.</param>
        /// <param name="DurationSeconds">The new duration in seconds.</param>
        /// <param name="ActorId">The employee who makes the change.</param>
        public sealed record ChangeDurationCommand(Guid GameId, Guid LockToken, int DurationSeconds, string ActorId);
}

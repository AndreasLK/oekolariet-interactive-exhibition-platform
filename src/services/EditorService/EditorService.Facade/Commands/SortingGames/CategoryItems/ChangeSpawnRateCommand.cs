using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.Commands.SortingGames.CategoryItems
{
        /// <summary>Changes how often an item appears.</summary>
        /// <param name="GameId">The sorting game.</param>
        /// <param name="CategoryItemId">The item.</param>
        /// <param name="LockToken">The edit lock token.</param>
        /// <param name="Count">How many times the item appears in each interval.</param>
        /// <param name="IntervalSeconds">The length of the interval in seconds.</param>
        /// <param name="ActorId">The employee who makes the change.</param>
        public sealed record ChangeSpawnRateCommand(Guid GameId, Guid CategoryItemId, Guid LockToken, int Count, int IntervalSeconds, string ActorId);
}

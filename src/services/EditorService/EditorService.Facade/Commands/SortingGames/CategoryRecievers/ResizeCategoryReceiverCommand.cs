using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.Commands.SortingGames.CategoryRecievers
{
        /// <summary>Makes a category larger or smaller.</summary>
        /// <param name="GameId">The sorting game.</param>
        /// <param name="CategoryReceiverId">The category to resize.</param>
        /// <param name="LockToken">The edit lock token.</param>
        /// <param name="ScalePercent">The new size in percent of the normal size.</param>
        /// <param name="ActorId">The employee who makes the change.</param>
        public sealed record ResizeCategoryReceiverCommand(Guid GameId, Guid CategoryReceiverId, Guid LockToken, int ScalePercent, string ActorId);
}

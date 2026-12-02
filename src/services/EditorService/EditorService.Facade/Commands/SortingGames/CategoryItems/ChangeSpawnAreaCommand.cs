using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.Commands.SortingGames.CategoryItems
{
        /// <summary>Moves or resizes the area where an item appears.</summary>
        /// <param name="GameId">The sorting game.</param>
        /// <param name="CategoryItemId">The item.</param>
        /// <param name="LockToken">The edit lock token.</param>
        /// <param name="X">The left edge in percent.</param>
        /// <param name="Y">The top edge in percent.</param>
        /// <param name="Width">The width in percent.</param>
        /// <param name="Height">The height in percent.</param>
        /// <param name="ActorId">The employee who makes the change.</param>
        public sealed record ChangeSpawnAreaCommand(Guid GameId, Guid CategoryItemId, Guid LockToken, double X, double Y, double Width, double Height, string ActorId);
}

using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.Commands.SortingGames.CategoryRecievers
{
        /// <summary>Moves a category to a new place on the screen.</summary>
        /// <param name="GameId">The sorting game.</param>
        /// <param name="CategoryReceiverId">The category to move.</param>
        /// <param name="LockToken">The edit lock token.</param>
        /// <param name="X">The new horizontal position in percent.</param>
        /// <param name="Y">The new vertical position in percent.</param>
        /// <param name="ActorId">The employee who makes the change.</param>
        public sealed record MoveCategoryReceiverCommand(Guid GameId, Guid CategoryReceiverId, Guid LockToken, double X, double Y, string ActorId);
}

using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.Commands.Games
{
        /// <summary>
        /// Asks to change the shape of the screen a game is made for.
        /// </summary>
        /// <param name="GameId">The game to change.</param>
        /// <param name="LockToken">The edit lock token.</param>
        /// <param name="ScreenFormat">The new shape as text, e.g. "Portrait9x16".</param>
        /// <param name="ActorId">The employee making the change.</param>
        public sealed record ChangeScreenFormatCommand(Guid GameId, Guid LockToken, string ScreenFormat, string ActorId);
}

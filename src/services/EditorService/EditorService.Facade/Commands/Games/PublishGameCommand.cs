using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.Commands.Games
{
        /// <summary>
        /// Publish a game and send it to the chosen screens.
        /// </summary>
        /// <param name="GameId">The game to publish.</param>
        /// <param name="LockToken">The token of the lock held by the employee.</param>
        /// <param name="ActorId">Who publishes the game.</param>
        /// <param name="ScreenIds">The screens to send the game to.</param>
        public sealed record PublishGameCommand(Guid GameId, Guid LockToken, string ActorId, IReadOnlyList<Guid> ScreenIds);
}

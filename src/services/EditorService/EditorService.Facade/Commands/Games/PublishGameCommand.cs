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
        /// <param name="Force">
        /// <see langword="true"/> to force immediate delivery even when a screen reports an active guest session;
        /// <see langword="false"/> (default) to queue busy screens until the current round finishes.
        /// </param>
        public sealed record PublishGameCommand(
                Guid GameId,
                Guid LockToken,
                string ActorId,
                IReadOnlyList<Guid> ScreenIds,
                bool Force = false);
}

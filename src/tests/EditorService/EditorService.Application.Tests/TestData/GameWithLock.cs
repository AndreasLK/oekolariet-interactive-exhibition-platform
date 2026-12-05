using EditorService.Domain.Entities.SortingGames;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Tests.TestData
{
        /// <summary>
        /// A game together with the lock token that lets the test edit it.
        /// </summary>
        /// <param name="Game">The locked game.</param>
        /// <param name="LockToken">The token the handler must be given to change the game.</param>
        public sealed record GameWithLock(SortingGameEntity Game, Guid LockToken);
}

using EditorService.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.Publishing
{
        /// <summary>
        /// Turns a game into the JSON the screen shows. The format belongs to the screen,
        /// so the builder lives in Infrastructure and can be changed without touching the application layer.
        /// </summary>
        public interface IGameSnapshotBuilder
        {
                /// <summary>
                /// Builds the snapshot of the game as it is right now.
                /// </summary>
                /// <param name="game">The published game.</param>
                /// <returns>The game as JSON, ready to send to a screen.</returns>
                public string Build(GameEntity game);
        }
}

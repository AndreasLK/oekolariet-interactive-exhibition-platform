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
                /// Builds what a screen shows for the game. Async, because the images' references are looked up in ContentService.
                /// </summary>
                /// <param name="game">The published game.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The screen document as JSON.</returns>
                public Task<string> BuildAsync(GameEntity game, CancellationToken cancellationToken);
        }
}

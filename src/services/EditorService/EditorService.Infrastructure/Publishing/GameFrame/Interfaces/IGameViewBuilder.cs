using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
using EditorService.Infrastructure.Publishing.ScreenDocuments;
using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.GameFrame.Interfaces
{
        /// <summary>
        /// Builds the game itself (view 3) for one game type. The frame around it is the same for all games,
        /// so a new game type only needs a new IGameViewBuilder.
        /// </summary>
        public interface IGameViewBuilder
        {
                /// <summary>Gets the game type this builder handles, e.g. SortingGame.</summary>
                public GameType GameType { get; }
                /// <summary>
                /// Builds the view with the game.
                /// </summary>
                /// <param name="game">The game to show.</param>
                /// <param name="onCompleted">What the frame does when the game ends, e.g. save the score and show the result.
                /// The game runs these actions; it does not decide them.</param>
                /// <param name="pictureReferences">Each image id with the reference the screen uses, "picture.{node}.{guid}".</param>
                /// <returns>The view with the game.</returns>
                public UiNode Build(GameEntity game, IReadOnlyList<UiAction> onCompleted, IReadOnlyDictionary<Guid, string> pictureReferences);
        }
}

using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Games.Responses
{
        /// <summary>
        /// The result of publishing: the game with its new status, and what happened on each screen.
        /// </summary>
        /// <param name="Game">The published game.</param>
        /// <param name="Screens">What happened on each chosen screen.</param>
        public sealed record PublishResultResponse(GameResponse Game, IReadOnlyList<ScreenPublishResultResponse> Screens);
}

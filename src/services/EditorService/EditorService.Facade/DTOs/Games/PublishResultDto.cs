using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.DTOs.Games
{
        /// <summary>
        /// The result of publishing a game: the game with its new status, and what happened on each screen.
        /// </summary>
        public sealed record PublishResultDto
        {
                /// <summary>Gets the published game.</summary>
                public required GameDto Game { get; init; }

                /// <summary>Gets what happened on each chosen screen.</summary>
                public required IReadOnlyList<ScreenPublishResultDto> Screens { get; init; }
        }
}

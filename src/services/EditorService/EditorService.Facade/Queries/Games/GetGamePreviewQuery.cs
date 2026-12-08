using System;

namespace EditorService.Facade.Queries.Games
{
        /// <summary>
        /// Asks for the screen document of one game, exactly as a screen would get it, without publishing.
        /// </summary>
        /// <param name="GameId">The game to preview.</param>
        public sealed record GetGamePreviewQuery(Guid GameId);
}

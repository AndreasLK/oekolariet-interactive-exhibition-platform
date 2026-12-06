using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Screens.Responses
{
        /// <summary>
        /// One exhibition screen the editor can publish a game to.
        /// </summary>
        /// <param name="Id">The unique identifier of the screen.</param>
        /// <param name="Name">The name of the screen, e.g. "Kælderen – affaldssortering".</param>
        /// <param name="Location">Where the screen is, or null if not set.</param>
        /// <param name="IsOnline">True when the screen is online right now.</param>
        /// <param name="CanAcceptChanges">False while a visitor is playing. A new game then waits until the round is over.</param>
        /// <param name="ResolutionWidth">The width of the screen in pixels, or null if unknown.</param>
        /// <param name="ResolutionHeight">The height of the screen in pixels, or null if unknown.</param>
        public sealed record ScreenResponse(
                Guid Id,
                string Name,
                string? Location,
                bool IsOnline,
                bool CanAcceptChanges,
                int? ResolutionWidth,
                int? ResolutionHeight);
}

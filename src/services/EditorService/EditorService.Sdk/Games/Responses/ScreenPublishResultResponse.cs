using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Games.Responses
{
        /// <summary>
        /// What happened when the game was sent to one screen.
        /// </summary>
        /// <param name="ScreenId">The screen the game was sent to.</param>
        /// <param name="Outcome">"Delivered", "Queued", "Offline", "NotApproved", "NotFound" or "Failed".</param>
        public sealed record ScreenPublishResultResponse(Guid ScreenId, string Outcome);
}

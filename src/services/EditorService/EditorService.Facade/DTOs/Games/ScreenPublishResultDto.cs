using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.DTOs.Games
{
        /// <summary>
        /// What happened when the game was sent to one screen.
        /// </summary>
        public sealed record ScreenPublishResultDto
        {
                /// <summary>Gets the screen the game was sent to.</summary>
                public required Guid ScreenId { get; init; }

                /// <summary>Gets what happened: "Delivered", "Queued", "Offline", "NotApproved", "NotFound" or "Failed".</summary>
                public required string Outcome { get; init; }
        }
}

using EditorService.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.Publishing
{
        /// <summary>
        /// Sends a published game to one exhibition screen.
        /// The application layer only knows WHAT is sent; Infrastructure decides HOW (e.g. HTTP to ScreenManager).
        /// </summary>
        public interface IScreenPublisher
        {
                /// <summary>
                /// Sends the game to one screen. A busy screen gets the game when its current round is over.
                /// Never throws because a screen is down; it returns <see cref="ScreenPublishOutcome.Failed"/> instead,
                /// so one screen cannot stop the others.
                /// </summary>
                /// <param name="screenId">The screen to send to.</param>
                /// <param name="payloadJson">The game as JSON, ready for the screen.</param>
                /// <param name="allowedImageIds">The ContentService images the screen may fetch for this game.</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns>What happened: delivered, queued or failed.</returns>
                public Task<ScreenPublishOutcome> PublishAsync(
                        Guid screenId,
                        string payloadJson,
                        IReadOnlyList<Guid> allowedImageIds,
                        CancellationToken cancellationToken);
        }
}

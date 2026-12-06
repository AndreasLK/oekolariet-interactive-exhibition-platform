using System;

namespace EditorService.Sdk.Games.Responses
{
        /// <summary>
        /// The last time the game was sent to one screen, and what happened.
        /// </summary>
        /// <param name="ScreenId">The screen the game was sent to.</param>
        /// <param name="Outcome">"Delivered", "Queued", "Offline", "NotApproved", "NotFound" or "Failed".</param>
        /// <param name="GameVersion">The version that was sent: the game's PublishedAt at that time.</param>
        /// <param name="SentAt">When it was sent.</param>
        public sealed record ScreenPublicationResponse(Guid ScreenId, string Outcome, DateTimeOffset GameVersion, DateTimeOffset SentAt);
}

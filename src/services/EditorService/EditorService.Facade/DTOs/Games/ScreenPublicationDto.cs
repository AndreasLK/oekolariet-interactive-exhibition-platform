using System;

namespace EditorService.Facade.DTOs.Games
{
        /// <summary>
        /// The last time the game was sent to one screen, and what happened.
        /// </summary>
        public sealed record ScreenPublicationDto
        {
                /// <summary>Gets the screen the game was sent to.</summary>
                public required Guid ScreenId { get; init; }

                /// <summary>Gets what happened, e.g. "Delivered" or "Queued".</summary>
                public required string Outcome { get; init; }

                /// <summary>Gets the version that was sent: the game's PublishedAt at that time.</summary>
                public required DateTimeOffset GameVersion { get; init; }

                /// <summary>Gets when it was sent.</summary>
                public required DateTimeOffset SentAt { get; init; }
        }
}

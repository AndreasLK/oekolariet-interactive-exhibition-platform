using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Domain.Entities
{
        /// <summary>
        /// Where a published game was sent, and what happened: one row per screen.
        /// When the game is sent to the same screen again, the row is updated.
        /// Part of the <see cref="GameEntity"/> aggregate and only changed through it.
        /// </summary>
        public sealed class ScreenPublicationEntity
        {
                /// <summary>
                /// Initializes a new instance of the <see cref="ScreenPublicationEntity"/> class for EF Core.
                /// Use <see cref="Create"/> to make a new screen publication.
                /// </summary>
                private ScreenPublicationEntity()
                {
                }

                /// <summary>Gets the unique identifier of the screen publication.</summary>
                public Guid Id { get; private set; }

                /// <summary>Gets the screen in ScreenManager the game was sent to.</summary>
                public Guid ScreenId { get; private set; }

                /// <summary>Gets what happened the last time the game was sent to the screen.</summary>
                public ScreenPublishOutcome Outcome { get; private set; }

                /// <summary>
                /// Gets the version of the game that was sent: the game's <c>PublishedAt</c> at that time.
                /// If the game is published again later, an older value here means the screen has an older version.
                /// </summary>
                public DateTimeOffset GameVersion { get; private set; }

                /// <summary>Gets when the game was last sent to the screen.</summary>
                public DateTimeOffset SentAt { get; private set; }

                /// <summary>
                /// Creates a new screen publication after checking the values.
                /// </summary>
                /// <param name="screenId">The screen the game was sent to.</param>
                /// <param name="outcome">What happened on the screen.</param>
                /// <param name="gameVersion">The game's <c>PublishedAt</c> when it was sent.</param>
                /// <param name="now">The current UTC time.</param>
                /// <returns>A new <see cref="ScreenPublicationEntity"/>.</returns>
                internal static ScreenPublicationEntity Create(Guid screenId, ScreenPublishOutcome outcome, DateTimeOffset gameVersion, DateTimeOffset now)
                {
                        if (screenId == Guid.Empty)
                        {
                                throw new DomainValidationException(message: "Screen ID cannot be empty.");
                        }

                        ScreenPublicationEntity publication = new()
                        {
                                Id = Guid.NewGuid(),
                                ScreenId = screenId
                        };

                        publication.Update(outcome: outcome, gameVersion: gameVersion, now: now);
                        return publication;
                }

                /// <summary>
                /// Records that the game was sent to the screen again.
                /// </summary>
                /// <param name="outcome">What happened on the screen this time.</param>
                /// <param name="gameVersion">The game's <c>PublishedAt</c> when it was sent.</param>
                /// <param name="now">The current UTC time.</param>
                internal void Update(ScreenPublishOutcome outcome, DateTimeOffset gameVersion, DateTimeOffset now)
                {
                        this.Outcome = outcome;
                        this.GameVersion = gameVersion;
                        this.SentAt = now;
                }
        }
}

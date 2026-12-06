using HighscoreService.Domain.Exceptions;

namespace HighscoreService.Domain.Entities
{
        /// <summary>
        /// Represents the per-item throw counts recorded during a single game play.
        /// </summary>
        /// <remarks>
        /// NON-STANDARD DECISION: Stores raw throw counts (<c>Correct</c>/<c>Wrong</c>) rather than point totals so
        /// <c>EditorService</c> can compute item error rates independently of per-game scoring weights.
        /// </remarks>
        public sealed record HighscoreItemThrow
        {
                /// <summary>
                /// Initializes a new instance of the <see cref="HighscoreItemThrow"/> record.
                /// </summary>
                /// <param name="itemId">Identifier of the waste/category item.</param>
                /// <param name="correct">Number of correct throws for this item (throw count, not points).</param>
                /// <param name="wrong">Number of wrong throws for this item (throw count, not points).</param>
                private HighscoreItemThrow(Guid itemId, int correct, int wrong)
                {
                        this.ItemId = itemId;
                        this.Correct = correct;
                        this.Wrong = wrong;
                }

                /// <summary>
                /// Gets the identifier of the waste/category item.
                /// </summary>
                public Guid ItemId { get; }

                /// <summary>
                /// Gets the number of correct throws for this item.
                /// </summary>
                public int Correct { get; }

                /// <summary>
                /// Gets the number of wrong throws for this item.
                /// </summary>
                public int Wrong { get; }

                /// <summary>
                /// Creates and validates a <see cref="HighscoreItemThrow"/> entry.
                /// </summary>
                /// <param name="itemId">Non-empty item identifier.</param>
                /// <param name="correct">Non-negative correct throw count.</param>
                /// <param name="wrong">Non-negative wrong throw count.</param>
                /// <returns>A validated <see cref="HighscoreItemThrow"/> instance.</returns>
                public static HighscoreItemThrow Create(Guid itemId, int correct, int wrong)
                {
                        // Guard against empty IDs and negative throw counts at the domain boundary.
                        if (itemId == Guid.Empty)
                        {
                                throw new DomainValidationException(message: "ItemId cannot be empty.");
                        }

                        if (correct < 0)
                        {
                                throw new DomainValidationException(message: "Correct throw count cannot be negative.");
                        }

                        if (wrong < 0)
                        {
                                throw new DomainValidationException(message: "Wrong throw count cannot be negative.");
                        }

                        return new HighscoreItemThrow(
                                itemId: itemId,
                                correct: correct,
                                wrong: wrong);
                }
        }
}


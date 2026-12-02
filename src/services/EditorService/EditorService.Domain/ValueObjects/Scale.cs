using EditorService.Domain.Exceptions;
using static EditorService.Domain.Common.DomainConstants;

namespace EditorService.Domain.ValueObjects
{
        /// <summary>
        /// The size of something on the game screen, in percent of its normal size.
        /// 100 is normal size. Used by both category receivers and category items.
        /// </summary>
        public sealed record Scale
        {
                /// <summary>Gets the size in percent of the normal size, e.g. 100.</summary>
                public int Percent { get; private init; }

                /// <summary>
                /// Initializes a new instance of the <see cref="Scale"/> class for EF Core.
                /// </summary>
                private Scale()
                {
                }

                /// <summary>
                /// Creates a new scale after checking that it is an allowed size.
                /// </summary>
                /// <param name="percent">The size in percent, from 60 to 150.</param>
                public Scale(int percent)
                {
                        bool isAllowedSize = percent >= MIN_SCALE_PERCENT && percent <= MAX_SCALE_PERCENT;
                        if (!isAllowedSize)
                        {
                                throw new DomainValidationException(message: $"Size must be between {MIN_SCALE_PERCENT} and {MAX_SCALE_PERCENT} percent.");
                        }

                        this.Percent = percent;
                }

                /// <summary>Gets the normal size, 100 percent.</summary>
                public static Scale Normal => new(percent: DEFAULT_SCALE_PERCENT);
        }
}

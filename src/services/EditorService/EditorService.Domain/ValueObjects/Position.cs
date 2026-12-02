using EditorService.Domain.Exceptions;
using static EditorService.Domain.Common.DomainConstants;

namespace EditorService.Domain.ValueObjects
{
        /// <summary>
        /// A point on the game screen, given in percent of the screen width and height.
        /// 0,0 is the top left corner and 100,100 is the bottom right corner.
        /// Percent is used instead of pixels, so the game looks the same on every screen size.
        /// </summary>
        public sealed record Position
        {
                /// <summary>Gets the horizontal position in percent of the screen width.</summary>
                public double X { get; private init; }

                /// <summary>Gets the vertical position in percent of the screen height.</summary>
                public double Y { get; private init; }

                /// <summary>
                /// Initializes a new instance of the <see cref="Position"/> class for EF Core.
                /// </summary>
                private Position()
                {
                }

                /// <summary>
                /// Creates a new position after checking that it is inside the screen.
                /// </summary>
                /// <param name="x">The horizontal position in percent (0-100).</param>
                /// <param name="y">The vertical position in percent (0-100).</param>
                public Position(double x, double y)
                {
                        this.X = ValidatePercent(value: x, fieldName: "X");
                        this.Y = ValidatePercent(value: y, fieldName: "Y");
                }

                /// <summary>
                /// Checks that a value is a percent between 0 and 100.
                /// </summary>
                /// <param name="value">The value to check.</param>
                /// <param name="fieldName">The name of the field, used in the error message.</param>
                /// <returns>The value, if it is valid.</returns>
                private static double ValidatePercent(double value, string fieldName)
                {
                        // 1. The value must be a real number.
                        if (double.IsNaN(d: value))
                        {
                                throw new DomainValidationException(message: $"{fieldName} must be a number.");
                        }

                        // 2. The value must be inside the screen: from 0 to 100 percent.
                        bool isInsideScreen = value >= MIN_PERCENT && value <= MAX_PERCENT;
                        if (!isInsideScreen)
                        {
                                throw new DomainValidationException(message: $"{fieldName} must be between {MIN_PERCENT} and {MAX_PERCENT} percent.");
                        }

                        return value;
                }
        }
}

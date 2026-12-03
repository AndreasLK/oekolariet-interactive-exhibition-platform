using EditorService.Domain.Exceptions;
using static EditorService.Domain.Common.DomainConstants;

namespace EditorService.Domain.ValueObjects
{
        /// <summary>
        /// A rectangle on the game screen where an item can appear, given in percent of the screen.
        /// X and Y are the top left corner. The whole rectangle must be inside the screen.
        /// </summary>
        public sealed record Area
        {
                /// <summary>Gets the left edge in percent of the screen width.</summary>
                public double X { get; private init; }

                /// <summary>Gets the top edge in percent of the screen height.</summary>
                public double Y { get; private init; }

                /// <summary>Gets the width in percent of the screen width.</summary>
                public double Width { get; private init; }

                /// <summary>Gets the height in percent of the screen height.</summary>
                public double Height { get; private init; }

                /// <summary>Gets the default area for a new item: the top half of the screen, above the category receivers.</summary>
                public static Area Default => new(x: 0, y: 0, width: 100, height: 50);

                /// <summary>
                /// Initializes a new instance of the <see cref="Area"/> class for EF Core.
                /// </summary>
                private Area()
                {
                }

                /// <summary>
                /// Creates a new area after checking that it is inside the screen.
                /// </summary>
                /// <param name="x">The left edge in percent (0-100).</param>
                /// <param name="y">The top edge in percent (0-100).</param>
                /// <param name="width">The width in percent. Must be larger than 0.</param>
                /// <param name="height">The height in percent. Must be larger than 0.</param>
                public Area(double x, double y, double width, double height)
                {
                        // 1. Check the corner.
                        ValidateCorner(value: x, fieldName: "X");
                        ValidateCorner(value: y, fieldName: "Y");

                        // 2. Check the size.
                        ValidateSize(value: width, fieldName: "Width");
                        ValidateSize(value: height, fieldName: "Height");

                        // 3. Check that the area does not go outside the screen.
                        ValidateInsideScreen(start: x, size: width, fieldName: "X + Width");
                        ValidateInsideScreen(start: y, size: height, fieldName: "Y + Height");

                        // 4. Everything is valid, so save the values.
                        this.X = x;
                        this.Y = y;
                        this.Width = width;
                        this.Height = height;
                }

                /// <summary>
                /// Checks that a corner value is between 0 and 100 percent.
                /// </summary>
                private static void ValidateCorner(double value, string fieldName)
                {
                        bool isOnScreen = value >= MIN_PERCENT && value <= MAX_PERCENT;
                        if (!isOnScreen)
                        {
                                throw new DomainValidationException(message: $"{fieldName} must be between 0 and 100 percent.");
                        }
                }

                /// <summary>
                /// Checks that a width or height is larger than 0 percent.
                /// </summary>
                private static void ValidateSize(double value, string fieldName)
                {
                        bool hasSize = value > MIN_PERCENT;
                        if (!hasSize)
                        {
                                throw new DomainValidationException(message: $"{fieldName} must be larger than 0 percent.");
                        }
                }

                /// <summary>
                /// Checks that the area ends inside the screen, e.g. that X + Width is not more than 100 percent.
                /// </summary>
                private static void ValidateInsideScreen(double start, double size, string fieldName)
                {
                        double end = start + size;
                        bool endsOnScreen = end <= MAX_PERCENT;
                        if (!endsOnScreen)
                        {
                                throw new DomainValidationException(message: $"{fieldName} cannot be more than 100 percent.");
                        }
                }
        }
}

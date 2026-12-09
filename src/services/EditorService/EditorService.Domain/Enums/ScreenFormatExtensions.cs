namespace EditorService.Domain.Enums
{
        /// <summary>
        /// What each screen format means in numbers.
        /// </summary>
        public static class ScreenFormatExtensions
        {
                /// <summary>
                /// Gets the shape of the format as width and height, e.g. 16 and 9 for Landscape16x9.
                /// </summary>
                /// <param name="format">The screen format.</param>
                /// <returns>The width and height of the shape.</returns>
                /// <exception cref="ArgumentOutOfRangeException">The format is not one of the known shapes.</exception>
                public static (int Width, int Height) ToAspectRatio(this ScreenFormat format)
                {
                        // A new format must be added here. Unknown formats fail instead of quietly becoming 16:9.
                        return format switch
                        {
                                ScreenFormat.Landscape16x9 => (16, 9),
                                ScreenFormat.Portrait9x16 => (9, 16),
                                ScreenFormat.Standard4x3 => (4, 3),
                                ScreenFormat.Square1x1 => (1, 1),
                                _ => throw new ArgumentOutOfRangeException(paramName: nameof(format), actualValue: format, message: "Unknown screen format.")
                        };
                }
        }
}

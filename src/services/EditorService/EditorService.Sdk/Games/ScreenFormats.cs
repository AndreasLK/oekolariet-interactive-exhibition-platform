namespace EditorService.Sdk.Games
{
        /// <summary>
        /// The screen formats the API accepts and sends, so callers never write the text themselves.
        /// The same names as ScreenFormat in the domain.
        /// </summary>
        public static class ScreenFormats
        {
                /// <summary>Wide, lying screen (16:9). The default.</summary>
                public const string LANDSCAPE_16X9 = "Landscape16x9";

                /// <summary>Tall, standing screen (9:16).</summary>
                public const string PORTRAIT_9X16 = "Portrait9x16";

                /// <summary>Almost square, lying screen (4:3).</summary>
                public const string STANDARD_4X3 = "Standard4x3";

                /// <summary>Square screen (1:1).</summary>
                public const string SQUARE_1X1 = "Square1x1";
        }
}

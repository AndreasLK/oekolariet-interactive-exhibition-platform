using System.Globalization;

namespace EditorService.Presentation.Components.Editor.Stage
{
        /// <summary>
        /// Writes numbers for CSS. CSS needs a dot (12.5%), but Danish culture would write a comma (12,5%),
        /// which the browser does not understand. InvariantCulture always writes a dot.
        /// </summary>
        public static class StageCss
        {
                /// <summary>Turns a number into a CSS percent, e.g. 12.5 → "12.5%".</summary>
                /// <param name="value">The number in percent.</param>
                /// <returns>The value as CSS, with a dot and a percent sign.</returns>
                public static string Percent(double value)
                {
                        return value.ToString(provider: CultureInfo.InvariantCulture) + "%";
                }

                /// <summary>
                /// Turns a number into a CSS size that follows the play area's shorter side, e.g. 20 → "20cqmin".
                /// The same size then looks right on a wide, tall or square screen.
                /// </summary>
                /// <param name="value">The size in percent of the shorter side.</param>
                /// <returns>The value as CSS, with a dot and "cqmin".</returns>
                public static string ShorterSide(double value)
                {
                        return value.ToString(provider: CultureInfo.InvariantCulture) + "cqmin";
                }
        }
}

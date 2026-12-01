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
        }
}

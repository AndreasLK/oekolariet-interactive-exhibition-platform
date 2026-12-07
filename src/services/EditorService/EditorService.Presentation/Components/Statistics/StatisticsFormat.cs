using System.Globalization;

namespace EditorService.Presentation.Components.Statistics
{
        /// <summary>
        /// Formats numbers on the statistics page the Danish way, so every component shows them alike.
        /// </summary>
        public static class StatisticsFormat
        {
                private static readonly CultureInfo DANISH = new(name: "da-DK");

                /// <summary>A whole number, e.g. "1.234".</summary>
                public static string Number(double value)
                {
                        return value.ToString(format: "N0", provider: DANISH);
                }

                /// <summary>A percent without decimals, e.g. "40 %".</summary>
                public static string Percent(double percent)
                {
                        return percent.ToString(format: "0", provider: DANISH) + " %";
                }
        }
}

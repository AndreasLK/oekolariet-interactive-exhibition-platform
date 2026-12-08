using System;
using System.Text.RegularExpressions;

namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// Builds a self-contained <c>data:image/svg+xml</c> URI for the default wheeled garbage bin
        /// shown on screens when a sorting category has no uploaded image override.
        /// </summary>
        public static partial class DefaultBinSvgUriBuilder
        {
                private const string DEFAULT_COLOR = "#6B7280";
                private const string DATA_URI_PREFIX = "data:image/svg+xml;utf8,";
                private const string WHEEL_COLOR = "#1F2A24";

                /// <summary>
                /// Returns a URL-encoded SVG data URI of a wheeled bin tinted with <paramref name="color"/>,
                /// falling back to <c>#6B7280</c> when <paramref name="color"/> is missing or not a valid hex color.
                /// </summary>
                /// <param name="color">Optional CSS hex color (e.g. <c>"#C62828"</c>).</param>
                /// <returns>A <c>data:image/svg+xml;utf8,...</c> URI ready for <c>&lt;img src="..."&gt;</c>.</returns>
                public static string Build(string? color)
                {
                        // Validate hex syntax so arbitrary markup can never be interpolated into the SVG string.
                        string safeColor = IsValidHexColor(color: color) ? color!.Trim() : DEFAULT_COLOR;

                        // Matches the 64x80 wheeled bin drawn in StageReceiver.razor so the kiosk matches the editor.
                        string svg =
                                $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 80\">"
                                + $"<rect x=\"0\" y=\"0\" width=\"64\" height=\"10\" rx=\"3\" fill=\"{safeColor}\"/>"
                                + "<rect x=\"0\" y=\"0\" width=\"64\" height=\"10\" rx=\"3\" fill=\"#000000\" fill-opacity=\"0.2\"/>"
                                + $"<rect x=\"4\" y=\"10\" width=\"56\" height=\"62\" rx=\"4\" fill=\"{safeColor}\"/>"
                                + $"<circle cx=\"16\" cy=\"74\" r=\"6\" fill=\"{WHEEL_COLOR}\"/>"
                                + $"<circle cx=\"48\" cy=\"74\" r=\"6\" fill=\"{WHEEL_COLOR}\"/>"
                                + "</svg>";

                        return DATA_URI_PREFIX + Uri.EscapeDataString(stringToEscape: svg);
                }

                private static bool IsValidHexColor(string? color)
                {
                        return !string.IsNullOrWhiteSpace(value: color) && HexColorRegex().IsMatch(input: color.Trim());
                }

                [GeneratedRegex(pattern: "^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
                private static partial Regex HexColorRegex();
        }
}

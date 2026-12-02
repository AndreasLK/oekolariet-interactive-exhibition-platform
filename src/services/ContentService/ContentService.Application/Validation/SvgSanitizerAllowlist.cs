using System.Text.RegularExpressions;

namespace ContentService.Application.Validation;

/// <summary>
/// Centralizes strict SVG element, attribute, namespace, and CSS allowlists for <see cref="SvgDocumentSanitizer"/>.
/// </summary>
// Extracted into a dedicated static allowlist so SvgDocumentSanitizer stays small, readable, and easy to audit.
internal static partial class SvgSanitizerAllowlist
{
        /// <summary>
        /// Canonical XML namespace URI for SVG 1.1 / SVG 2 documents.
        /// </summary>
        internal const string SVG_NAMESPACE = "http://www.w3.org/2000/svg";

        /// <summary>
        /// Legacy XLink XML namespace URI used by older SVG exporters for <c>xlink:href</c>.
        /// </summary>
        internal const string XLINK_NAMESPACE = "http://www.w3.org/1999/xlink";

        /// <summary>
        /// Standard XML namespace URI for <c>xml:space</c> and <c>xml:lang</c>.
        /// </summary>
        internal const string XML_NAMESPACE = "http://www.w3.org/XML/1998/namespace";

        /// <summary>
        /// Required root element local name for SVG documents.
        /// </summary>
        internal const string SVG_ROOT_ELEMENT_NAME = "svg";

        /// <summary>
        /// Element name for embedded SVG stylesheets.
        /// </summary>
        internal const string STYLE_ELEMENT_NAME = "style";

        /// <summary>
        /// Attribute name for inline SVG style rules.
        /// </summary>
        internal const string STYLE_ATTRIBUTE_NAME = "style";

        /// <summary>
        /// Prefix identifying inline DOM event handler attributes (for example <c>onload</c>, <c>onclick</c>).
        /// </summary>
        internal const string EVENT_ATTRIBUTE_PREFIX = "on";

        /// <summary>
        /// Required prefix for safe same-document fragment references (for example <c>#gradient-1</c>).
        /// </summary>
        internal const char FRAGMENT_PREFIX = '#';

        /// <summary>
        /// Allowlist of static SVG elements permitted in sanitized exhibition graphics.
        /// </summary>
        // Pro: Blocks <script>, <foreignObject>, <a>, <image>, <feImage>, and SMIL <animate>/<set> mutation vectors by default.
        // Con: Interactive SVG links and raster-in-SVG <image> embeds are stripped; designers must upload pure vector assets.
        internal static readonly IReadOnlySet<string> ALLOWED_ELEMENTS = new HashSet<string>(StringComparer.Ordinal)
        {
                "svg", "g", "defs", "symbol", "use", "title", "desc", "metadata", "style", "view",
                "path", "rect", "circle", "ellipse", "line", "polyline", "polygon",
                "text", "tspan", "textPath",
                "linearGradient", "radialGradient", "stop", "pattern", "clipPath", "mask", "marker",
                "filter", "feBlend", "feColorMatrix", "feComponentTransfer", "feComposite",
                "feConvolveMatrix", "feDiffuseLighting", "feDisplacementMap", "feDropShadow",
                "feFlood", "feFuncA", "feFuncB", "feFuncG", "feFuncR", "feGaussianBlur",
                "feMerge", "feMergeNode", "feMorphology", "feOffset", "feSpecularLighting",
                "feTile", "feTurbulence", "feDistantLight", "fePointLight", "feSpotLight"
        };

        /// <summary>
        /// Allowlist of SVG geometry, presentation, gradient, filter, and accessibility attributes.
        /// </summary>
        internal static readonly IReadOnlySet<string> ALLOWED_ATTRIBUTES = new HashSet<string>(StringComparer.Ordinal)
        {
                "id", "class", "style", "viewBox", "preserveAspectRatio", "width", "height",
                "x", "y", "x1", "y1", "x2", "y2", "cx", "cy", "r", "rx", "ry", "dx", "dy",
                "d", "points", "fill", "fill-opacity", "fill-rule", "stroke", "stroke-width",
                "stroke-linecap", "stroke-linejoin", "stroke-miterlimit", "stroke-dasharray",
                "stroke-dashoffset", "stroke-opacity", "opacity", "color", "display", "visibility",
                "overflow", "clip-path", "clip-rule", "mask", "filter", "transform", "transform-origin",
                "gradientUnits", "gradientTransform", "spreadMethod", "patternUnits",
                "patternContentUnits", "patternTransform", "clipPathUnits", "maskUnits",
                "maskContentUnits", "filterUnits", "primitiveUnits", "offset", "stop-color",
                "stop-opacity", "font-family", "font-size", "font-style", "font-weight",
                "letter-spacing", "word-spacing", "text-anchor", "dominant-baseline",
                "alignment-baseline", "rotate", "textLength", "lengthAdjust", "markerWidth",
                "markerHeight", "refX", "refY", "orient", "markerUnits", "marker-start",
                "marker-mid", "marker-end", "href", "stdDeviation", "in", "in2", "result",
                "mode", "type", "values", "operator", "k1", "k2", "k3", "k4", "flood-color",
                "flood-opacity", "lighting-color", "surfaceScale", "specularConstant",
                "specularExponent", "diffuseConstant", "kernelMatrix", "order", "divisor",
                "bias", "targetX", "targetY", "edgeMode", "preserveAlpha", "baseFrequency",
                "numOctaves", "seed", "stitchTiles", "scale", "xChannelSelector",
                "yChannelSelector", "azimuth", "elevation", "pointsAtX", "pointsAtY",
                "pointsAtZ", "limitingConeAngle", "role", "aria-label", "aria-hidden",
                "focusable", "tabindex", "space", "lang"
        };

        /// <summary>
        /// Attributes that carry URI references and must be restricted to local <c>#id</c> fragments.
        /// </summary>
        internal static readonly IReadOnlySet<string> URI_ATTRIBUTES = new HashSet<string>(StringComparer.Ordinal)
        {
                "href"
        };

        /// <summary>
        /// Presentation attributes that accept CSS-style <c>url(...)</c> references (such as gradients or clip-paths).
        /// </summary>
        internal static readonly IReadOnlySet<string> PAINT_URL_ATTRIBUTES = new HashSet<string>(StringComparer.Ordinal)
        {
                "fill", "stroke", "filter", "clip-path", "mask",
                "marker-start", "marker-mid", "marker-end"
        };

        /// <summary>
        /// CSS substrings that are unconditionally rejected to prevent obfuscated external fetches or legacy script execution.
        /// </summary>
        // Rejects CSS comments (/*), backslash escapes (\), @import/@font-face rules, and legacy scriptable schemes.
        private static readonly string[] FORBIDDEN_CSS_SUBSTRINGS =
        [
                "/*", "\\", "@import", "@font-face", "expression(", "-moz-binding", "behavior:",
                "javascript:", "vbscript:", "data:"
        ];

        /// <summary>
        /// Matches <c>url(...)</c> tokens inside CSS or SVG presentation attributes so non-fragment targets can be rejected.
        /// </summary>
        [GeneratedRegex(@"url\s*\(\s*(['""]?)(?<target>[^)'""]+)\1\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex UrlFunctionRegex();

        /// <summary>
        /// Validates that a URI attribute value is a safe local fragment reference (e.g., <c>#my-gradient</c>).
        /// </summary>
        /// <param name="attributeValue">Raw attribute value from the XML reader.</param>
        /// <returns><c>true</c> if the value is a valid local <c>#id</c> fragment; otherwise <c>false</c>.</returns>
        internal static bool IsSafeFragmentReference(string attributeValue)
        {
                if (string.IsNullOrWhiteSpace(value: attributeValue))
                {
                        return false;
                }

                string trimmed = attributeValue.Trim();

                // Require a '#' prefix followed by at least one non-whitespace identifier character.
                return trimmed.Length > 1 && trimmed[0] == FRAGMENT_PREFIX;
        }

        /// <summary>
        /// Validates that a CSS string or paint attribute contains no dangerous schemes, obfuscation, or external <c>url(...)</c> targets.
        /// </summary>
        /// <param name="cssText">Raw CSS text or SVG presentation attribute value.</param>
        /// <returns><c>true</c> if the text is safe to emit; otherwise <c>false</c>.</returns>
        internal static bool IsSafeCssOrPaintValue(string cssText)
        {
                if (string.IsNullOrWhiteSpace(value: cssText))
                {
                        return true;
                }

                // Fail closed on CSS obfuscation tokens (comments, backslash escapes) or dangerous rules/schemes.
                foreach (string forbidden in FORBIDDEN_CSS_SUBSTRINGS)
                {
                        if (cssText.Contains(value: forbidden, comparisonType: StringComparison.OrdinalIgnoreCase))
                        {
                                return false;
                        }
                }

                // Allow url(...) only when every target is a local #fragment reference (e.g., url(#grad)).
                foreach (Match match in UrlFunctionRegex().Matches(input: cssText))
                {
                        string target = match.Groups["target"].Value;
                        if (!IsSafeFragmentReference(attributeValue: target))
                        {
                                return false;
                        }
                }

                // Reject bare 'url(' calls that did not match the well-formed url(#id) pattern above.
                int urlCount = CountOccurrences(source: cssText, token: "url(");
                int validUrlCount = UrlFunctionRegex().Count(input: cssText);
                return urlCount == validUrlCount;
        }

        /// <summary>
        /// Counts case-insensitive occurrences of a token without regex backtracking.
        /// </summary>
        private static int CountOccurrences(string source, string token)
        {
                int count = 0;
                int index = 0;

                while ((index = source.IndexOf(value: token, startIndex: index, comparisonType: StringComparison.OrdinalIgnoreCase)) >= 0)
                {
                        count++;
                        index += token.Length;
                }

                return count;
        }
}


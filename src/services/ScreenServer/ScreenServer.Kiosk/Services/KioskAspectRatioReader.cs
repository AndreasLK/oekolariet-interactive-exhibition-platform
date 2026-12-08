using System.Globalization;
using System.Text.Json;

namespace ScreenServer.Kiosk.Services;

/// <summary>
/// Extracts <c>AspectWidth</c> and <c>AspectHeight</c> from a rendered <c>JsonUiRenderer</c> document's
/// <c>AspectRatioFrame</c> node so CSS can dynamically fit any aspect ratio inside the kiosk viewport.
/// </summary>
public static class KioskAspectRatioReader
{
        private const int DEFAULT_ASPECT_WIDTH = 16;
        private const int DEFAULT_ASPECT_HEIGHT = 9;
        private const string NODE_TYPE_ASPECT_FRAME = "AspectRatioFrame";

        /// <summary>
        /// Returns an inline CSS custom-property declaration (<c>--frame-w: W; --frame-h: H;</c>) parsed from
        /// <paramref name="documentJson"/>, falling back to <c>16:9</c> when no <c>AspectRatioFrame</c> is present.
        /// </summary>
        /// <param name="documentJson">The active kiosk JSON UI document.</param>
        /// <returns>An inline CSS style string setting <c>--frame-w</c> and <c>--frame-h</c>.</returns>
        public static string BuildCssVariables(string? documentJson)
        {
                (double width, double height) = ReadAspectRatio(documentJson: documentJson);
                return FormattableString.Invariant(
                        formattable: $"--frame-w: {width}; --frame-h: {height};");
        }

        private static (double Width, double Height) ReadAspectRatio(string? documentJson)
        {
                if (string.IsNullOrWhiteSpace(value: documentJson))
                {
                        return (DEFAULT_ASPECT_WIDTH, DEFAULT_ASPECT_HEIGHT);
                }

                try
                {
                        using JsonDocument doc = JsonDocument.Parse(json: documentJson);
                        if (doc.RootElement.TryGetProperty(propertyName: "shell", value: out JsonElement shell)
                                && TryFindAspectFrame(node: shell, aspect: out (double Width, double Height) found))
                        {
                                return found;
                        }
                }
                catch (JsonException)
                {
                        // Malformed JSON falls back safely to 16:9 without breaking kiosk rendering.
                }

                return (DEFAULT_ASPECT_WIDTH, DEFAULT_ASPECT_HEIGHT);
        }

        private static bool TryFindAspectFrame(JsonElement node, out (double Width, double Height) aspect)
        {
                aspect = default;
                if (node.ValueKind != JsonValueKind.Object)
                {
                        return false;
                }

                if (node.TryGetProperty(propertyName: "type", value: out JsonElement typeProp)
                        && string.Equals(a: typeProp.GetString(), b: NODE_TYPE_ASPECT_FRAME, comparisonType: StringComparison.OrdinalIgnoreCase)
                        && node.TryGetProperty(propertyName: "props", value: out JsonElement props)
                        && TryReadPositiveDouble(props: props, key: "AspectWidth", value: out double width)
                        && TryReadPositiveDouble(props: props, key: "AspectHeight", value: out double height))
                {
                        aspect = (width, height);
                        return true;
                }

                if (!node.TryGetProperty(propertyName: "children", value: out JsonElement children)
                        || children.ValueKind != JsonValueKind.Array)
                {
                        return false;
                }

                foreach (JsonElement child in children.EnumerateArray())
                {
                        if (TryFindAspectFrame(node: child, aspect: out aspect))
                        {
                                return true;
                        }
                }

                return false;
        }

        private static bool TryReadPositiveDouble(JsonElement props, string key, out double value)
        {
                value = 0;
                if (props.ValueKind != JsonValueKind.Object
                        || !props.TryGetProperty(propertyName: key, value: out JsonElement prop))
                {
                        return false;
                }

                if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(value: out double numeric) && numeric > 0)
                {
                        value = numeric;
                        return true;
                }

                if (prop.ValueKind == JsonValueKind.String
                        && double.TryParse(s: prop.GetString(), style: NumberStyles.Float, provider: CultureInfo.InvariantCulture, result: out double parsed)
                        && parsed > 0)
                {
                        value = parsed;
                        return true;
                }

                return false;
        }
}

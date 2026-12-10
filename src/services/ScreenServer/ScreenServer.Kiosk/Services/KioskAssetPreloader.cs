namespace ScreenServer.Kiosk.Services;

using System.Text.RegularExpressions;

/// <summary>
/// Extracts unique local asset URLs from an active kiosk UI package so <c>KioskPage</c> can
/// preload and decode all game images before a visitor starts playing.
/// </summary>
public static partial class KioskAssetPreloader
{
        private const string ASSET_URL_PATTERN = @"/api/screen/assets/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}";

        /// <summary>
        /// Scans <paramref name="documentJson"/> for distinct local <c>/api/screen/assets/{guid}</c> URLs
        /// while preserving first-seen order.
        /// </summary>
        /// <param name="documentJson">The rewritten UI package JSON document, or <see langword="null"/>.</param>
        /// <returns>An ordered, deduplicated list of asset URLs to preload.</returns>
        public static IReadOnlyList<string> ExtractAssetUrls(string? documentJson)
        {
                if (string.IsNullOrWhiteSpace(value: documentJson))
                {
                        return [];
                }

                List<string> urls = [];
                HashSet<string> seen = new(comparer: StringComparer.OrdinalIgnoreCase);

                // Match rewritten local asset paths directly so JSON escaping or property nesting does not matter.
                foreach (Match match in AssetUrlRegex().Matches(input: documentJson))
                {
                        if (seen.Add(item: match.Value))
                        {
                                urls.Add(item: match.Value);
                        }
                }

                return urls;
        }

        [GeneratedRegex(pattern: ASSET_URL_PATTERN, options: RegexOptions.CultureInvariant)]
        private static partial Regex AssetUrlRegex();
}

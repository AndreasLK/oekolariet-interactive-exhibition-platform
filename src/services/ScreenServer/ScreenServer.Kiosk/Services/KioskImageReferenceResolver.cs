namespace ScreenServer.Kiosk.Services;

/// <summary>
/// Resolves Content Service <c>picture.{node}.{guid}</c> references into local Screen Server asset URLs
/// as a defense-in-depth fallback alongside <c>PackageDocumentRewriter</c>.
/// </summary>
public static class KioskImageReferenceResolver
{
        private const string PICTURE_REFERENCE_PREFIX = "picture.";
        private const string LOCAL_ASSET_ROUTE_PREFIX = "/api/screen/assets/";
        private const char REFERENCE_SEPARATOR = '.';
        private const int EXPECTED_SEGMENT_COUNT = 3;
        private const int IMAGE_ID_SEGMENT_INDEX = 2;

        /// <summary>
        /// Resolves <paramref name="imageReference"/> to a local <c>/api/screen/assets/{guid}</c> URL when it uses
        /// the <c>picture.{node}.{guid}</c> format; otherwise returns the reference unchanged.
        /// </summary>
        /// <param name="imageReference">Raw or pre-rewritten image reference from a JSON UI node.</param>
        /// <returns>A same-origin URL suitable for kiosk offline rendering.</returns>
        public static string Resolve(string imageReference)
        {
                if (string.IsNullOrWhiteSpace(value: imageReference))
                {
                        return string.Empty;
                }

                // Already-rewritten local routes or standard URLs pass straight through untouched.
                if (!imageReference.StartsWith(value: PICTURE_REFERENCE_PREFIX, comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        return imageReference;
                }

                string[] segments = imageReference.Split(separator: REFERENCE_SEPARATOR);
                if (segments.Length != EXPECTED_SEGMENT_COUNT
                        || !Guid.TryParse(input: segments[IMAGE_ID_SEGMENT_INDEX], result: out Guid imageId))
                {
                        return imageReference;
                }

                return $"{LOCAL_ASSET_ROUTE_PREFIX}{imageId:D}";
        }
}


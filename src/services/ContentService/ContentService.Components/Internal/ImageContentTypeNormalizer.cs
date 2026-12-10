namespace ContentService.Components.Internal;

/// <summary>
/// Normalizes browser-reported image MIME types to ContentService's canonical image allowlist.
/// </summary>
internal static class ImageContentTypeNormalizer
{
        private const string MIME_PNG = "image/png";
        private const string MIME_JPEG = "image/jpeg";
        private const string MIME_WEBP = "image/webp";
        private const string MIME_GIF = "image/gif";
        private const string MIME_SVG = "image/svg+xml";
        private const string LEGACY_JPG_MIME = "image/jpg";
        private const string LEGACY_SVG_MIME = "image/svg";
        private const string TEXT_XML_MIME = "text/xml";
        private const string APPLICATION_XML_MIME = "application/xml";
        private const string GENERIC_BINARY_MIME = "application/octet-stream";
        private const char MIME_PARAMETER_SEPARATOR = ';';

        /// <summary>
        /// Normalizes browser-reported MIME types to ContentService's canonical allowlist (<c>image/png</c>, <c>image/jpeg</c>, <c>image/webp</c>, <c>image/svg+xml</c>).
        /// </summary>
        /// <param name="rawContentType">The content type reported by <c>IBrowserFile.ContentType</c>.</param>
        /// <param name="fileName">The original file name used as fallback when browsers report blank or generic/XML MIME types.</param>
        /// <returns>The normalized lowercase MIME type string.</returns>
        public static string Normalize(
                string? rawContentType,
                string fileName)
        {
                string mediaType = StripMimeParameters(rawContentType: rawContentType);

                // Some browsers (notably older Windows/Chromium setups) report non-standard "image/jpg" or "image/svg".
                if (mediaType == LEGACY_JPG_MIME)
                {
                        return MIME_JPEG;
                }

                if (mediaType == LEGACY_SVG_MIME)
                {
                        return MIME_SVG;
                }

                string extension = Path.GetExtension(path: fileName).ToLowerInvariant();

                // Windows/OS MIME registries often report .svg files as text/xml, application/xml, or empty/octet-stream;
                // infer image/svg+xml from the .svg extension because the server enforces SvgDocumentSanitizer on upload.
                if (extension == ".svg" && IsGenericOrXmlMime(mediaType: mediaType))
                {
                        return MIME_SVG;
                }

                // Some Windows browsers emit an empty string or application/octet-stream for .webp files; infer from extension only as fallback.
                // Note: the server still checks the real magic bytes in ImageHeaderSignatureValidator (or XML in SvgDocumentSanitizer), so extension fallback never bypasses security.
                if (!string.IsNullOrEmpty(value: mediaType) && mediaType != GENERIC_BINARY_MIME)
                {
                        return mediaType;
                }

                return extension switch
                {
                        ".png" => MIME_PNG,
                        ".jpg" or ".jpeg" => MIME_JPEG,
                        ".webp" => MIME_WEBP,
                        ".gif" => MIME_GIF,
                        _ => GENERIC_BINARY_MIME
                };
        }

        /// <summary>
        /// Strips optional MIME parameters (such as <c>; charset=utf-8</c>) and normalizes casing.
        /// </summary>
        private static string StripMimeParameters(string? rawContentType)
        {
                string trimmed = (rawContentType ?? string.Empty).Trim();
                int parameterIndex = trimmed.IndexOf(value: MIME_PARAMETER_SEPARATOR);
                string bareMediaType = parameterIndex >= 0
                        ? trimmed[..parameterIndex].Trim()
                        : trimmed;
                return bareMediaType.ToLowerInvariant();
        }

        /// <summary>
        /// Returns <c>true</c> when a browser-reported MIME type is blank, generic binary, or generic XML.
        /// </summary>
        private static bool IsGenericOrXmlMime(string mediaType)
        {
                return string.IsNullOrEmpty(value: mediaType)
                        || mediaType == GENERIC_BINARY_MIME
                        || mediaType == TEXT_XML_MIME
                        || mediaType == APPLICATION_XML_MIME;
        }
}


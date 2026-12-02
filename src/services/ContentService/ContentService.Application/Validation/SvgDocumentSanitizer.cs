using System.Text;
using System.Xml;
using ContentService.Domain.Common;
using ContentService.Domain.Exceptions;

namespace ContentService.Application.Validation;

/// <summary>
/// Streams and sanitizes untrusted SVG payloads into canonical UTF-8 XML using strict allowlist filtering.
/// </summary>
// Architecture Choice — Streaming XmlReader/XmlWriter Sanitization vs. XDocument DOM vs. Reject-Only Validation:
// - Pro (Streaming): Bounds managed memory on up to 10 MiB uploads, avoids XDocument object-tree amplification, and catches XXE/DTDs before parsing.
// - Pro (Allowlist + Re-serialization): Strips benign-but-untrusted comments, processing instructions (<?xml-stylesheet?>), <script>, <foreignObject>, SMIL tags, and external URIs.
// - Con: Re-serializing mutates the uploaded byte stream (changing FileSizeBytes/Sha256Hash vs. client bytes) and DtdProcessing.Prohibit rejects SVGs with <!DOCTYPE> headers.
public static class SvgDocumentSanitizer
{
        /// <summary>
        /// Maximum XML element nesting depth permitted to prevent deep-tree CPU or stack exhaustion.
        /// </summary>
        private const int MAX_XML_DEPTH = 64;

        /// <summary>
        /// Maximum total XML nodes permitted in a single SVG document.
        /// </summary>
        private const int MAX_XML_NODES = 20_000;

        /// <summary>
        /// Sanitizes an uploaded SVG byte payload and returns canonical UTF-8 XML bytes.
        /// </summary>
        /// <param name="rawPayload">Raw uploaded SVG bytes.</param>
        /// <param name="maxOutputBytes">Maximum allowed sanitized payload size in bytes.</param>
        /// <returns>Canonical UTF-8 SVG bytes containing only allowlisted elements, attributes, and local fragment references.</returns>
        /// <exception cref="DomainValidationException">Thrown when the payload is empty, malformed XML, uses prohibited DTDs, lacks an <c>&lt;svg&gt;</c> root, or exceeds size/complexity limits.</exception>
        public static byte[] Sanitize(byte[] rawPayload, long maxOutputBytes)
        {
                ArgumentNullException.ThrowIfNull(argument: rawPayload);

                if (rawPayload.Length < DomainConstants.MIN_IMAGE_SIZE_BYTES)
                {
                        throw new DomainValidationException(message: "Uploaded SVG payload cannot be empty.");
                }

                // UTF-8 without BOM keeps stored blobs canonical and predictable for Content-Length and SHA-256 hashing.
                Encoding utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                XmlReaderSettings readerSettings = CreateSecureReaderSettings(maxCharacters: DomainConstants.MAX_IMAGE_SIZE_BYTES);
                XmlWriterSettings writerSettings = CreateWriterSettings(encoding: utf8NoBom);

                using MemoryStream inputStream = new MemoryStream(buffer: rawPayload, writable: false);
                using MemoryStream outputStream = new MemoryStream();

                try
                {
                        using XmlReader reader = XmlReader.Create(input: inputStream, settings: readerSettings);
                        using XmlWriter writer = XmlWriter.Create(output: outputStream, settings: writerSettings);
                        SanitizeXmlStream(reader: reader, writer: writer);
                        writer.Flush();
                }
                catch (XmlException ex)
                {
                        // Translate XML parser/DTD rejections into DomainValidationException so the API returns 400 Bad Request instead of 500.
                        throw new DomainValidationException(message: "Uploaded SVG is malformed or uses prohibited XML constructs.", innerException: ex);
                }

                byte[] sanitizedBytes = outputStream.ToArray();
                ValidateOutputSize(sanitizedBytes: sanitizedBytes, maxOutputBytes: maxOutputBytes);
                return sanitizedBytes;
        }

        /// <summary>
        /// Creates hardened <see cref="XmlReaderSettings"/> that block DTDs, XXE external resolvers, comments, and processing instructions.
        /// </summary>
        private static XmlReaderSettings CreateSecureReaderSettings(long maxCharacters)
        {
                return new XmlReaderSettings
                {
                        DtdProcessing = DtdProcessing.Prohibit,
                        XmlResolver = null,
                        MaxCharactersInDocument = maxCharacters,
                        MaxCharactersFromEntities = 0,
                        IgnoreComments = true,
                        IgnoreProcessingInstructions = true,
                        IgnoreWhitespace = false
                };
        }

        /// <summary>
        /// Creates <see cref="XmlWriterSettings"/> for canonical UTF-8 SVG serialization.
        /// </summary>
        private static XmlWriterSettings CreateWriterSettings(Encoding encoding)
        {
                return new XmlWriterSettings
                {
                        Encoding = encoding,
                        Indent = false,
                        OmitXmlDeclaration = true
                };
        }

        /// <summary>
        /// Iterates the XML token stream, enforcing root, namespace, depth, node-count, and allowlist rules.
        /// </summary>
        private static void SanitizeXmlStream(XmlReader reader, XmlWriter writer)
        {
                bool hasRootElement = false;
                int? skipSubtreeDepth = null;
                int? styleElementDepth = null;
                int nodeCount = 0;

                while (reader.Read())
                {
                        nodeCount++;
                        EnforceComplexityLimits(depth: reader.Depth, nodeCount: nodeCount);

                        if (skipSubtreeDepth.HasValue)
                        {
                                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == skipSubtreeDepth.Value)
                                {
                                        skipSubtreeDepth = null;
                                }

                                continue;
                        }

                        if (reader.NodeType == XmlNodeType.Element)
                        {
                                bool isStyleStart = !reader.IsEmptyElement
                                        && string.Equals(a: reader.LocalName, b: SvgSanitizerAllowlist.STYLE_ELEMENT_NAME, comparisonType: StringComparison.Ordinal)
                                        && string.Equals(a: reader.NamespaceURI, b: SvgSanitizerAllowlist.SVG_NAMESPACE, comparisonType: StringComparison.Ordinal);

                                skipSubtreeDepth = ProcessStartElement(reader: reader, writer: writer, hasRootElement: ref hasRootElement);

                                if (!skipSubtreeDepth.HasValue && isStyleStart && !styleElementDepth.HasValue)
                                {
                                        styleElementDepth = reader.Depth;
                                }

                                continue;
                        }

                        ProcessNonElementNode(reader: reader, writer: writer, isInsideStyleElement: styleElementDepth.HasValue);

                        if (reader.NodeType == XmlNodeType.EndElement && styleElementDepth.HasValue && reader.Depth == styleElementDepth.Value)
                        {
                                styleElementDepth = null;
                        }
                }

                if (!hasRootElement)
                {
                        throw new DomainValidationException(message: "Uploaded SVG does not contain a root <svg> element.");
                }
        }

        /// <summary>
        /// Validates and writes an allowed start element, or returns the depth to skip if disallowed.
        /// </summary>
        private static int? ProcessStartElement(XmlReader reader, XmlWriter writer, ref bool hasRootElement)
        {
                if (!hasRootElement)
                {
                        ValidateSvgRootElement(reader: reader);
                        hasRootElement = true;
                }

                bool isAllowedSvgElement = string.Equals(a: reader.NamespaceURI, b: SvgSanitizerAllowlist.SVG_NAMESPACE, comparisonType: StringComparison.Ordinal)
                        && SvgSanitizerAllowlist.ALLOWED_ELEMENTS.Contains(item: reader.LocalName);

                if (!isAllowedSvgElement)
                {
                        return reader.IsEmptyElement ? null : reader.Depth;
                }

                bool isEmptyElement = reader.IsEmptyElement;
                writer.WriteStartElement(prefix: reader.Prefix, localName: reader.LocalName, ns: reader.NamespaceURI);
                CopyAllowedAttributes(reader: reader, writer: writer);

                if (isEmptyElement)
                {
                        writer.WriteEndElement();
                }

                return null;
        }

        /// <summary>
        /// Ensures the document root element is <c>&lt;svg&gt;</c> in the SVG XML namespace.
        /// </summary>
        private static void ValidateSvgRootElement(XmlReader reader)
        {
                bool isSvgRoot = string.Equals(a: reader.LocalName, b: SvgSanitizerAllowlist.SVG_ROOT_ELEMENT_NAME, comparisonType: StringComparison.Ordinal)
                        && string.Equals(a: reader.NamespaceURI, b: SvgSanitizerAllowlist.SVG_NAMESPACE, comparisonType: StringComparison.Ordinal);

                if (!isSvgRoot)
                {
                        throw new DomainValidationException(message: "Uploaded SVG must have a root <svg> element in the http://www.w3.org/2000/svg namespace.");
                }
        }

        /// <summary>
        /// Copies only allowlisted, non-event, safe-URI attributes from the current element.
        /// </summary>
        private static void CopyAllowedAttributes(XmlReader reader, XmlWriter writer)
        {
                if (!reader.MoveToFirstAttribute())
                {
                        return;
                }

                do
                {
                        if (IsNamespaceDeclaration(reader: reader))
                        {
                                WriteSafeNamespaceDeclaration(reader: reader, writer: writer);
                                continue;
                        }

                        if (!IsAllowedAttribute(reader: reader))
                        {
                                continue;
                        }

                        writer.WriteAttributeString(prefix: reader.Prefix, localName: reader.LocalName, ns: reader.NamespaceURI, value: reader.Value);
                }
                while (reader.MoveToNextAttribute());

                reader.MoveToElement();
        }

        /// <summary>
        /// Returns <c>true</c> if the current attribute is an <c>xmlns</c> declaration.
        /// </summary>
        private static bool IsNamespaceDeclaration(XmlReader reader)
        {
                return string.Equals(a: reader.Prefix, b: "xmlns", comparisonType: StringComparison.Ordinal)
                        || string.Equals(a: reader.LocalName, b: "xmlns", comparisonType: StringComparison.Ordinal);
        }

        /// <summary>
        /// Preserves only SVG, XLink, and XML namespace declarations, dropping foreign XML namespaces (such as XHTML).
        /// </summary>
        private static void WriteSafeNamespaceDeclaration(XmlReader reader, XmlWriter writer)
        {
                bool isSafeNamespace = string.Equals(a: reader.Value, b: SvgSanitizerAllowlist.SVG_NAMESPACE, comparisonType: StringComparison.Ordinal)
                        || string.Equals(a: reader.Value, b: SvgSanitizerAllowlist.XLINK_NAMESPACE, comparisonType: StringComparison.Ordinal)
                        || string.Equals(a: reader.Value, b: SvgSanitizerAllowlist.XML_NAMESPACE, comparisonType: StringComparison.Ordinal);

                if (!isSafeNamespace)
                {
                        return;
                }

                writer.WriteAttributeString(prefix: reader.Prefix, localName: reader.LocalName, ns: reader.NamespaceURI, value: reader.Value);
        }

        /// <summary>
        /// Checks whether the current attribute is allowlisted and its value passes URI/CSS safety checks.
        /// </summary>
        private static bool IsAllowedAttribute(XmlReader reader)
        {
                if (reader.LocalName.StartsWith(value: SvgSanitizerAllowlist.EVENT_ATTRIBUTE_PREFIX, comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        return false;
                }

                bool isAllowedNamespace = string.IsNullOrEmpty(value: reader.NamespaceURI)
                        || string.Equals(a: reader.NamespaceURI, b: SvgSanitizerAllowlist.XLINK_NAMESPACE, comparisonType: StringComparison.Ordinal)
                        || string.Equals(a: reader.NamespaceURI, b: SvgSanitizerAllowlist.XML_NAMESPACE, comparisonType: StringComparison.Ordinal);

                if (!isAllowedNamespace || !SvgSanitizerAllowlist.ALLOWED_ATTRIBUTES.Contains(item: reader.LocalName))
                {
                        return false;
                }

                if (SvgSanitizerAllowlist.URI_ATTRIBUTES.Contains(item: reader.LocalName))
                {
                        return SvgSanitizerAllowlist.IsSafeFragmentReference(attributeValue: reader.Value);
                }

                if (string.Equals(a: reader.LocalName, b: SvgSanitizerAllowlist.STYLE_ATTRIBUTE_NAME, comparisonType: StringComparison.Ordinal)
                        || SvgSanitizerAllowlist.PAINT_URL_ATTRIBUTES.Contains(item: reader.LocalName))
                {
                        return SvgSanitizerAllowlist.IsSafeCssOrPaintValue(cssText: reader.Value);
                }

                return true;
        }

        /// <summary>
        /// Writes safe text, whitespace, or closing elements while filtering unsafe <c>&lt;style&gt;</c> blocks and CDATA.
        /// </summary>
        private static void ProcessNonElementNode(XmlReader reader, XmlWriter writer, bool isInsideStyleElement)
        {
                switch (reader.NodeType)
                {
                        case XmlNodeType.EndElement:
                                writer.WriteEndElement();
                                break;
                        case XmlNodeType.Text:
                        case XmlNodeType.CDATA:
                                WriteSafeText(value: reader.Value, writer: writer, isInsideStyleElement: isInsideStyleElement);
                                break;
                        case XmlNodeType.Whitespace:
                        case XmlNodeType.SignificantWhitespace:
                                writer.WriteWhitespace(ws: reader.Value);
                                break;
                }
        }

        /// <summary>
        /// Emits text content, enforcing CSS/paint safety checks only inside <c>&lt;style&gt;</c> elements.
        /// </summary>
        private static void WriteSafeText(string value, XmlWriter writer, bool isInsideStyleElement)
        {
                if (isInsideStyleElement && !SvgSanitizerAllowlist.IsSafeCssOrPaintValue(cssText: value))
                {
                        return;
                }

                writer.WriteString(text: value);
        }

        /// <summary>
        /// Enforces maximum XML nesting depth and total node count to prevent complexity DoS attacks.
        /// </summary>
        private static void EnforceComplexityLimits(int depth, int nodeCount)
        {
                if (depth > MAX_XML_DEPTH || nodeCount > MAX_XML_NODES)
                {
                        throw new DomainValidationException(message: "Uploaded SVG exceeds maximum allowed XML complexity limits.");
                }
        }

        /// <summary>
        /// Verifies the sanitized SVG byte count remains within allowed storage bounds.
        /// </summary>
        private static void ValidateOutputSize(byte[] sanitizedBytes, long maxOutputBytes)
        {
                if (sanitizedBytes.Length < DomainConstants.MIN_IMAGE_SIZE_BYTES || sanitizedBytes.Length > maxOutputBytes)
                {
                        throw new DomainValidationException(message: $"Sanitized SVG payload size ({sanitizedBytes.Length} bytes) is outside allowed bounds.");
                }
        }
}

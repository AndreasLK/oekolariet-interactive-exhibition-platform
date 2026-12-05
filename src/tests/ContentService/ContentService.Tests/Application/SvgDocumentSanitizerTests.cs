using System.Text;
using ContentService.Application.Validation;
using ContentService.Domain.Common;
using ContentService.Domain.Exceptions;

namespace ContentService.Tests.Application;

/// <summary>
/// Unit tests verifying security sanitization, allowlisting, and DoS limits in <see cref="SvgDocumentSanitizer"/>.
/// </summary>
public sealed class SvgDocumentSanitizerTests
{
        private const string VALID_SVG =
                """
                <?xml version="1.0" encoding="utf-8"?>
                <!-- harmless designer comment -->
                <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 100 100">
                  <defs>
                    <linearGradient id="grad">
                      <stop offset="0%" stop-color="#00aa55" />
                      <stop offset="100%" stop-color="#0055aa" />
                    </linearGradient>
                  </defs>
                  <style>.shape { fill: url(#grad); }</style>
                  <rect id="box" class="shape" x="10" y="10" width="80" height="80" />
                  <use xlink:href="#box" />
                </svg>
                """;

        /// <summary>
        /// Verifies valid SVG vector graphics, gradients, and local <c>#fragment</c> references are preserved.
        /// </summary>
        [Fact]
        public void Sanitize_ValidSvgWithDefsAndFragments_PreservesVectorContent()
        {
                byte[] rawBytes = Encoding.UTF8.GetBytes(s: VALID_SVG);

                byte[] sanitizedBytes = SvgDocumentSanitizer.Sanitize(
                        rawPayload: rawBytes,
                        maxOutputBytes: DomainConstants.MAX_IMAGE_SIZE_BYTES);
                string sanitizedXml = Encoding.UTF8.GetString(bytes: sanitizedBytes);

                Assert.Contains(expectedSubstring: "<linearGradient", actualString: sanitizedXml, comparisonType: StringComparison.Ordinal);
                Assert.Contains(expectedSubstring: "url(#grad)", actualString: sanitizedXml, comparisonType: StringComparison.Ordinal);
                Assert.Contains(expectedSubstring: "#box", actualString: sanitizedXml, comparisonType: StringComparison.Ordinal);
                Assert.DoesNotContain(expectedSubstring: "harmless designer comment", actualString: sanitizedXml, comparisonType: StringComparison.Ordinal);
        }

        /// <summary>
        /// Verifies active XSS payloads (<c>&lt;script&gt;</c>, <c>onload</c>, <c>&lt;foreignObject&gt;</c>, SMIL, PIs, and external URIs) are stripped.
        /// </summary>
        [Fact]
        public void Sanitize_SvgWithActiveVectors_StripsDangerousElementsAndAttributes()
        {
                const string MALICIOUS_SVG =
                        """
                        <?xml-stylesheet type="text/xsl" href="https://evil.example/xss.xsl"?>
                        <svg xmlns="http://www.w3.org/2000/svg" xmlns:xhtml="http://www.w3.org/1999/xhtml" onload="alert(1)" viewBox="0 0 10 10">
                          <script>alert(1)</script>
                          <foreignObject><xhtml:div>evil</xhtml:div></foreignObject>
                          <a href="javascript:alert(1)"><rect width="10" height="10" /></a>
                          <animate attributeName="href" to="javascript:alert(1)" />
                          <use href="https://evil.example/sprite.svg#icon" />
                          <rect x="0" y="0" width="10" height="10" onclick="alert(2)" fill="url(https://evil.example/p)" style="color:red; /*x*/ background:url(http://evil.example/a)" />
                          <style>@import url(https://evil.example/a.css);</style>
                        </svg>
                        """;
                byte[] rawBytes = Encoding.UTF8.GetBytes(s: MALICIOUS_SVG);

                byte[] sanitizedBytes = SvgDocumentSanitizer.Sanitize(
                        rawPayload: rawBytes,
                        maxOutputBytes: DomainConstants.MAX_IMAGE_SIZE_BYTES);
                string sanitizedXml = Encoding.UTF8.GetString(bytes: sanitizedBytes);

                Assert.DoesNotContain(expectedSubstring: "script", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "onload", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "onclick", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "foreignObject", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "animate", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "xml-stylesheet", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "evil.example", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "javascript:", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(expectedSubstring: "@import", actualString: sanitizedXml, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.Contains(expectedSubstring: "<rect", actualString: sanitizedXml, comparisonType: StringComparison.Ordinal);
        }

        /// <summary>
        /// Verifies DTDs/XXE, malformed XML, non-SVG roots, and missing SVG namespaces are rejected with <see cref="DomainValidationException"/>.
        /// </summary>
        /// <param name="invalidXml">The invalid or prohibited XML payload.</param>
        [Theory]
        [InlineData("")]
        [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect></svg>")]
        [InlineData("<!DOCTYPE svg [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]><svg xmlns=\"http://www.w3.org/2000/svg\"><text>&xxe;</text></svg>")]
        [InlineData("<html xmlns=\"http://www.w3.org/1999/xhtml\"><body>not svg</body></html>")]
        [InlineData("<svg><rect width=\"10\" height=\"10\" /></svg>")]
        public void Sanitize_InvalidOrProhibitedXml_ThrowsDomainValidationException(string invalidXml)
        {
                byte[] rawBytes = Encoding.UTF8.GetBytes(s: invalidXml);

                Assert.Throws<DomainValidationException>(() => SvgDocumentSanitizer.Sanitize(
                        rawPayload: rawBytes,
                        maxOutputBytes: DomainConstants.MAX_IMAGE_SIZE_BYTES));
        }

        /// <summary>
        /// Verifies deeply nested XML trees exceeding the complexity cap are rejected to prevent stack or CPU DoS.
        /// </summary>
        [Fact]
        public void Sanitize_DeeplyNestedSvg_ThrowsDomainValidationException()
        {
                const int EXCESSIVE_DEPTH = 70;
                StringBuilder builder = new();
                builder.Append(value: "<svg xmlns=\"http://www.w3.org/2000/svg\">");
                for (int i = 0; i < EXCESSIVE_DEPTH; i++)
                {
                        builder.Append(value: "<g>");
                }

                for (int i = 0; i < EXCESSIVE_DEPTH; i++)
                {
                        builder.Append(value: "</g>");
                }

                builder.Append(value: "</svg>");
                byte[] rawBytes = Encoding.UTF8.GetBytes(s: builder.ToString());

                Assert.Throws<DomainValidationException>(() => SvgDocumentSanitizer.Sanitize(
                        rawPayload: rawBytes,
                        maxOutputBytes: DomainConstants.MAX_IMAGE_SIZE_BYTES));
        }

        /// <summary>
        /// Verifies non-<c>&lt;style&gt;</c> text nodes (such as <c>&lt;text&gt;</c> and <c>&lt;title&gt;</c>) preserve
        /// benign characters that would be rejected inside CSS blocks.
        /// </summary>
        [Fact]
        public void Sanitize_TextElementWithBackslashOrDataPrefix_PreservesTextContent()
        {
                const string SVG_WITH_TEXT =
                        """
                        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">
                          <title>data: exhibition diagram</title>
                          <text x="10" y="20">100% \ 2</text>
                        </svg>
                        """;
                byte[] rawBytes = Encoding.UTF8.GetBytes(s: SVG_WITH_TEXT);

                byte[] sanitizedBytes = SvgDocumentSanitizer.Sanitize(
                        rawPayload: rawBytes,
                        maxOutputBytes: DomainConstants.MAX_IMAGE_SIZE_BYTES);
                string sanitizedXml = Encoding.UTF8.GetString(bytes: sanitizedBytes);

                Assert.Contains(expectedSubstring: "data: exhibition diagram", actualString: sanitizedXml, comparisonType: StringComparison.Ordinal);
                Assert.Contains(expectedSubstring: "100% \\ 2", actualString: sanitizedXml, comparisonType: StringComparison.Ordinal);
        }
}


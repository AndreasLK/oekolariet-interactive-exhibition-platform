using ContentService.Api.Common;
using ContentService.Domain.Common;
using ContentService.Facade.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace ContentService.Tests.Api;

/// <summary>
/// Unit tests verifying SVG security response headers in <see cref="ImageContentResponseHeaders"/>.
/// </summary>
public sealed class SvgSecurityHeaderTests
{
        /// <summary>
        /// Verifies <c>image/svg+xml</c> responses emit a restrictive <c>Content-Security-Policy</c> sandbox header.
        /// </summary>
        [Fact]
        public void Configure_WhenSvgContentType_SetsContentSecurityPolicyHeader()
        {
                DefaultHttpContext httpContext = new();
                ImageMetadataDto metadata = CreateMetadata(contentType: DomainConstants.CONTENT_TYPE_SVG, fileName: "icon.svg");

                ImageContentResponseHeaders.Configure(response: httpContext.Response, metadata: metadata);

                Assert.Equal(
                        expected: ApiConstants.SVG_CONTENT_SECURITY_POLICY_HEADER_VALUE,
                        actual: httpContext.Response.Headers[HeaderNames.ContentSecurityPolicy].ToString());
                Assert.Equal(
                        expected: ApiConstants.CONTENT_TYPE_OPTIONS_NOSNIFF,
                        actual: httpContext.Response.Headers[HeaderNames.XContentTypeOptions].ToString());
        }

        /// <summary>
        /// Verifies raster image responses do not emit the SVG-specific <c>Content-Security-Policy</c> header.
        /// </summary>
        [Fact]
        public void Configure_WhenPngContentType_DoesNotSetContentSecurityPolicyHeader()
        {
                DefaultHttpContext httpContext = new();
                ImageMetadataDto metadata = CreateMetadata(contentType: DomainConstants.CONTENT_TYPE_PNG, fileName: "photo.png");

                ImageContentResponseHeaders.Configure(response: httpContext.Response, metadata: metadata);

                Assert.False(condition: httpContext.Response.Headers.ContainsKey(key: HeaderNames.ContentSecurityPolicy));
        }

        private static ImageMetadataDto CreateMetadata(string contentType, string fileName)
        {
                return new ImageMetadataDto
                {
                        Id = Guid.NewGuid(),
                        ExternalId = "hub-1_test",
                        PictureReference = "picture.hub-1.test",
                        FileName = fileName,
                        ContentType = contentType,
                        SizeBytes = 128,
                        Sha256Hash = new string(c: 'a', count: DomainConstants.SHA256_HEX_LENGTH),
                        AltText = null,
                        AlbumPath = null,
                        Tags = [],
                        CreatedAt = DateTimeOffset.UtcNow,
                        ConcurrencyStamp = Guid.NewGuid()
                };
        }
}

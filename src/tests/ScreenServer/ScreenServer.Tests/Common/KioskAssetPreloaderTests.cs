namespace ScreenServer.Tests.Common;

using ScreenServer.Kiosk.Services;

/// <summary>
/// Unit tests verifying <see cref="KioskAssetPreloader"/> extracts deduplicated local asset URLs.
/// </summary>
public sealed class KioskAssetPreloaderTests
{
        /// <summary>
        /// Ensures null or whitespace documents return an empty preload list.
        /// </summary>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ExtractAssetUrls_ReturnsEmpty_WhenDocumentIsMissing(string? json)
        {
                IReadOnlyList<string> result = KioskAssetPreloader.ExtractAssetUrls(documentJson: json);

                Assert.Empty(collection: result);
        }

        /// <summary>
        /// Ensures distinct <c>/api/screen/assets/{guid}</c> URLs are extracted once in first-seen order.
        /// </summary>
        [Fact]
        public void ExtractAssetUrls_ReturnsDeduplicatedUrlsInOrder()
        {
                Guid firstId = Guid.Parse(input: "11111111-1111-1111-1111-111111111111");
                Guid secondId = Guid.Parse(input: "22222222-2222-2222-2222-222222222222");
                string json = $$"""
                        {
                                "views": {
                                        "game": {
                                                "targets": [
                                                        { "image": "/api/screen/assets/{{firstId}}" }
                                                ],
                                                "items": [
                                                        { "image": "/api/screen/assets/{{secondId}}" },
                                                        { "image": "/api/screen/assets/{{firstId}}" }
                                                ]
                                        }
                                }
                        }
                        """;

                IReadOnlyList<string> result = KioskAssetPreloader.ExtractAssetUrls(documentJson: json);

                Assert.Equal(
                        expected:
                        [
                                $"/api/screen/assets/{firstId:D}",
                                $"/api/screen/assets/{secondId:D}"
                        ],
                        actual: result);
        }
}

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Entities;

namespace ScreenServer.Tests.Packages;

/// <summary>
/// Unit tests verifying that <see cref="PackageIntegrityVerifier"/> computes bundle checksums
/// matching ContentService's canonical colon-delimited asset hashing protocol.
/// </summary>
public sealed class PackageIntegrityVerifierTests
{
        private const string STORAGE_NODE_ID = "node-1";
        private const string ASSET_SHA256 = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string IMPLEMENTATION_JSON = "{\"type\":\"sorting\"}";
        private const string IMAGE_CONTENT_TYPE = "image/jpeg";
        private const long IMAGE_SIZE_BYTES = 1024;
        private const int LENGTH_PREFIX_BYTES = 4;

        /// <summary>
        /// Verifies that <see cref="PackageIntegrityVerifier.ComputeBundleChecksum"/> uses the colon separator
        /// (<c>{node}:{guid}:{sha256}</c>) so bundles resolved by ContentService pass verification on the kiosk.
        /// </summary>
        [Fact]
        public void ComputeBundleChecksum_WithAssets_MatchesContentServiceColonDelimitedProtocol()
        {
                // Arrange
                Guid imageId = Guid.Parse(input: "f00fdf91-14a2-4d18-9730-41de1589372e");
                ScreenBundleAsset asset = new(
                        ImageId: imageId,
                        PictureReference: $"picture.{STORAGE_NODE_ID}.{imageId:D}",
                        ExternalId: $"{STORAGE_NODE_ID}_{imageId:D}",
                        ContentType: IMAGE_CONTENT_TYPE,
                        SizeBytes: IMAGE_SIZE_BYTES,
                        Sha256Hash: ASSET_SHA256);
                ScreenBundlePackage package = new(
                        TemplateId: null,
                        TemplateSchemaJson: null,
                        ImplementationJson: IMPLEMENTATION_JSON,
                        Assets: [asset],
                        BundleChecksum: string.Empty);

                string expectedContentServiceChecksum = ComputeExpectedContentServiceChecksum(
                        templateSchemaJson: null,
                        implementationJson: IMPLEMENTATION_JSON,
                        storageNodeId: STORAGE_NODE_ID,
                        imageId: imageId,
                        sha256Hash: ASSET_SHA256);

                PackageIntegrityVerifier verifier = new();

                // Act
                string actualChecksum = verifier.ComputeBundleChecksum(package: package);

                // Assert
                Assert.Equal(expected: expectedContentServiceChecksum, actual: actualChecksum);
        }

        /// <summary>
        /// Independently computes the exact canonical bundle checksum emitted by ContentService's
        /// <c>PublishBundleChecksumCalculator</c> to guard against cross-service protocol drift.
        /// </summary>
        private static string ComputeExpectedContentServiceChecksum(
                string? templateSchemaJson,
                string implementationJson,
                string storageNodeId,
                Guid imageId,
                string sha256Hash)
        {
                using IncrementalHash sha256 = IncrementalHash.CreateHash(hashAlgorithm: HashAlgorithmName.SHA256);

                // ContentService length-prefixes template schema, implementation JSON, and each "{node}:{guid}:{sha256}" asset record.
                AppendLengthPrefixed(sha256: sha256, value: templateSchemaJson ?? string.Empty);
                AppendLengthPrefixed(sha256: sha256, value: implementationJson);
                AppendLengthPrefixed(sha256: sha256, value: $"{storageNodeId}:{imageId:D}:{sha256Hash}");

                return Convert.ToHexStringLower(inArray: sha256.GetHashAndReset());
        }

        /// <summary>
        /// Writes a 4-byte big-endian UTF-8 byte length header followed by the UTF-8 bytes into <paramref name="sha256"/>.
        /// </summary>
        private static void AppendLengthPrefixed(IncrementalHash sha256, string value)
        {
                // Big-endian length framing matches BinaryPrimitives.WriteInt32BigEndian in both ContentService and ScreenServer.
                byte[] utf8 = Encoding.UTF8.GetBytes(s: value);
                byte[] lengthPrefix = new byte[LENGTH_PREFIX_BYTES];
                BinaryPrimitives.WriteInt32BigEndian(destination: lengthPrefix, value: utf8.Length);
                sha256.AppendData(data: lengthPrefix);
                sha256.AppendData(data: utf8);
        }
}

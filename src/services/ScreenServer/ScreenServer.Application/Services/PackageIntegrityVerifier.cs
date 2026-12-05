namespace ScreenServer.Application.Services;

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;
using ScreenServer.Domain.Exceptions;

/// <summary>
/// Validates canonical bundle checksums and per-asset SHA-256 digests against Content Service rules.
/// </summary>
public sealed class PackageIntegrityVerifier
{
        private const int LENGTH_PREFIX_BYTE_COUNT = 4;
        private const char EXTERNAL_ID_SEPARATOR = '_';

        /// <summary>
        /// Computes the canonical SHA-256 bundle checksum for a package using length-prefixed UTF-8 segments.
        /// </summary>
        /// <param name="package">The raw, unrewritten package to hash.</param>
        /// <returns>The lowercase hexadecimal SHA-256 digest.</returns>
        public string ComputeBundleChecksum(ScreenBundlePackage package)
        {
                ArgumentNullException.ThrowIfNull(argument: package);

                // Sort assets canonically by ImageId (hyphenated lowercase) then StorageNodeId
                // so bundle verification matches ContentService's PublishBundleChecksumCalculator.
                List<ScreenBundleAsset> orderedAssets = package.Assets
                        .OrderBy(keySelector: static asset => asset.ImageId.ToString(format: "D"), comparer: StringComparer.Ordinal)
                        .ThenBy(keySelector: this.ExtractStorageNodeId, comparer: StringComparer.Ordinal)
                        .ToList();

                using IncrementalHash hasher = IncrementalHash.CreateHash(hashAlgorithm: HashAlgorithmName.SHA256);

                // Length-prefix every segment so concatenation boundaries can never collide (e.g., "ab"+"c" vs "a"+"bc").
                this.AppendLengthPrefixedUtf8(hasher: hasher, value: package.TemplateSchemaJson ?? string.Empty);
                this.AppendLengthPrefixedUtf8(hasher: hasher, value: package.ImplementationJson);

                foreach (ScreenBundleAsset asset in orderedAssets)
                {
                        string storageNodeId = this.ExtractStorageNodeId(asset: asset);
                        string assetRecord = $"{storageNodeId}{ScreenServerConstants.CHECKSUM_FIELD_SEPARATOR}{asset.ImageId:D}{ScreenServerConstants.CHECKSUM_FIELD_SEPARATOR}{asset.Sha256Hash.ToLowerInvariant()}";
                        this.AppendLengthPrefixedUtf8(hasher: hasher, value: assetRecord);
                }

                byte[] hashBytes = hasher.GetHashAndReset();
                return Convert.ToHexStringLower(inArray: hashBytes);
        }

        /// <summary>
        /// Verifies that the package's declared <see cref="ScreenBundlePackage.BundleChecksum"/> matches the computed canonical checksum.
        /// </summary>
        /// <param name="package">The raw package to validate.</param>
        /// <exception cref="PackageIntegrityException">Thrown when required fields are missing or the checksum does not match.</exception>
        public void VerifyBundleChecksum(ScreenBundlePackage package)
        {
                ArgumentNullException.ThrowIfNull(argument: package);

                if (string.IsNullOrWhiteSpace(value: package.ImplementationJson))
                {
                        throw new PackageIntegrityException(message: "Package ImplementationJson must not be empty.");
                }

                if (string.IsNullOrWhiteSpace(value: package.BundleChecksum))
                {
                        throw new PackageIntegrityException(message: "Package BundleChecksum must not be empty.");
                }

                // Compare declared checksum case-insensitively to tolerate uppercase/lowercase hex formatting from callers.
                string expectedChecksum = this.ComputeBundleChecksum(package: package);

                if (!string.Equals(a: expectedChecksum, b: package.BundleChecksum, comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        throw new PackageIntegrityException(
                                message: $"Bundle checksum mismatch. Expected '{expectedChecksum}', received '{package.BundleChecksum}'.");
                }
        }

        /// <summary>
        /// Verifies that a staged asset file on disk matches its expected byte length and SHA-256 digest.
        /// </summary>
        /// <param name="filePath">Full path to the staged asset file.</param>
        /// <param name="asset">Expected asset metadata.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous verification operation.</returns>
        /// <exception cref="PackageIntegrityException">Thrown when file size or SHA-256 hash mismatches.</exception>
        public async Task VerifyAssetFileAsync(
                string filePath,
                ScreenBundleAsset asset,
                CancellationToken cancellationToken)
        {
                ArgumentException.ThrowIfNullOrWhiteSpace(argument: filePath);
                ArgumentNullException.ThrowIfNull(argument: asset);

                // Check exact byte length before hashing to fail fast on truncated downloads or corrupted partial files.
                FileInfo fileInfo = new(fileName: filePath);

                if (!fileInfo.Exists || fileInfo.Length != asset.SizeBytes)
                {
                        throw new PackageIntegrityException(
                                message: $"Asset '{asset.ImageId}' size mismatch. Expected {asset.SizeBytes} bytes.");
                }

                await using FileStream stream = new(
                        path: filePath,
                        mode: FileMode.Open,
                        access: FileAccess.Read,
                        share: FileShare.Read);

                // Stream the file directly into SHA-256 instead of buffering the entire asset in memory.
                byte[] hashBytes = await SHA256.HashDataAsync(source: stream, cancellationToken: cancellationToken);
                string actualHash = Convert.ToHexStringLower(inArray: hashBytes);

                if (!string.Equals(a: actualHash, b: asset.Sha256Hash, comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        throw new PackageIntegrityException(
                                message: $"Asset '{asset.ImageId}' SHA-256 mismatch. Expected '{asset.Sha256Hash}', computed '{actualHash}'.");
                }
        }

        /// <summary>
        /// Extracts the owning Content Service storage node identifier from <see cref="ScreenBundleAsset.ExternalId"/>
        /// (formatted <c>{node}_{guid}</c>) or <see cref="ScreenBundleAsset.PictureReference"/> (<c>picture.{node}.{guid}</c>).
        /// </summary>
        /// <param name="asset">Asset metadata record.</param>
        /// <returns>The storage node identifier, defaulting to <c>"node"</c> if neither field includes one.</returns>
        private string ExtractStorageNodeId(ScreenBundleAsset asset)
        {
                int separatorIndex = asset.ExternalId.IndexOf(value: EXTERNAL_ID_SEPARATOR);

                if (separatorIndex > 0)
                {
                        return asset.ExternalId[..separatorIndex];
                }

                // Fallback to parsing picture.{node}.{guid} if ExternalId lacks a node prefix.
                string[] parts = asset.PictureReference.Split(separator: '.');
                return parts.Length >= 3 ? parts[1] : "node";
        }

        /// <summary>
        /// Appends a 4-byte big-endian UTF-8 byte length followed by the UTF-8 payload to the incremental hash.
        /// </summary>
        /// <param name="hasher">Active incremental SHA-256 hash.</param>
        /// <param name="value">String segment to hash.</param>
        private void AppendLengthPrefixedUtf8(IncrementalHash hasher, string value)
        {
                byte[] utf8Bytes = Encoding.UTF8.GetBytes(s: value);
                byte[] lengthPrefix = new byte[LENGTH_PREFIX_BYTE_COUNT];
                BinaryPrimitives.WriteInt32BigEndian(destination: lengthPrefix, value: utf8Bytes.Length);

                hasher.AppendData(data: lengthPrefix);
                hasher.AppendData(data: utf8Bytes);
        }
}


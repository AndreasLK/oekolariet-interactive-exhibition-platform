namespace ScreenServer.Domain.Entities;

/// <summary>
/// Represents an asset included in an incoming UI bundle package.
/// </summary>
/// <param name="ImageId">Unique identifier of the image asset.</param>
/// <param name="PictureReference">Shard-aware reference string (<c>picture.{node}.{guid}</c>) used in raw JSON.</param>
/// <param name="ExternalId">URL-safe external identifier (<c>{node}_{guid}</c>) from Content Service.</param>
/// <param name="ContentType">Normalized MIME type of the image binary.</param>
/// <param name="SizeBytes">Expected byte length of the image payload.</param>
/// <param name="Sha256Hash">Lowercase hex SHA-256 digest of the image payload.</param>
/// <param name="InlineBase64Content">Optional inline base64 payload for standalone/dev deployments without upstream fetch.</param>
public sealed record ScreenBundleAsset(
        Guid ImageId,
        string PictureReference,
        string ExternalId,
        string ContentType,
        long SizeBytes,
        string Sha256Hash,
        string? InlineBase64Content = null);


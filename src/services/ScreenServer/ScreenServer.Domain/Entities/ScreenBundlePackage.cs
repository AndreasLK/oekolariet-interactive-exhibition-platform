namespace ScreenServer.Domain.Entities;

/// <summary>
/// Represents a self-contained UI experience package delivered to the Screen Server.
/// </summary>
/// <param name="TemplateId">Optional template identifier associated with the experience.</param>
/// <param name="TemplateSchemaJson">Optional raw template schema JSON.</param>
/// <param name="ImplementationJson">Raw <c>ALKsPersonalUI.Json</c> document or implementation JSON.</param>
/// <param name="Assets">Deduplicated, deterministically ordered list of required image assets.</param>
/// <param name="BundleChecksum">Canonical SHA-256 checksum sealing the raw JSON and asset digests.</param>
/// <param name="SequenceVersion">Monotonic version assigned on deployment for Last-Write-Wins ordering.</param>
/// <param name="DeployedAtUtc">UTC timestamp when the bundle was staged on the Screen Server.</param>
public sealed record ScreenBundlePackage(
        Guid? TemplateId,
        string? TemplateSchemaJson,
        string ImplementationJson,
        IReadOnlyList<ScreenBundleAsset> Assets,
        string BundleChecksum,
        long SequenceVersion = 0,
        DateTimeOffset DeployedAtUtc = default);


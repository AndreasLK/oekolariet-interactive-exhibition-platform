namespace ScreenServer.Domain.Entities;

/// <summary>
/// Represents the currently active UI package along with its locally rewritten JSON projection.
/// </summary>
/// <param name="Package">The verified raw bundle package.</param>
/// <param name="ResolvedImplementationJson">Implementation JSON with <c>picture.*</c> references rewritten to local asset endpoints.</param>
/// <param name="ResolvedTemplateSchemaJson">Optional template schema JSON with <c>picture.*</c> references rewritten to local asset endpoints.</param>
public sealed record ActivePackageSnapshot(
        ScreenBundlePackage Package,
        string ResolvedImplementationJson,
        string? ResolvedTemplateSchemaJson);


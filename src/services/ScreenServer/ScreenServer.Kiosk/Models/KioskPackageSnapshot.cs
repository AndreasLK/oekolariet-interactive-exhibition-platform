namespace ScreenServer.Kiosk.Models;

/// <summary>
/// Active UI package payload fetched from the local Screen Server host.
/// </summary>
/// <param name="Package">Package metadata.</param>
/// <param name="ResolvedImplementationJson">Rewritten <c>ALKsPersonalUI.Json</c> document JSON.</param>
/// <param name="ResolvedTemplateSchemaJson">Optional rewritten template schema JSON.</param>
public sealed record KioskPackageSnapshot(
        KioskPackageMetadata Package,
        string ResolvedImplementationJson,
        string? ResolvedTemplateSchemaJson);


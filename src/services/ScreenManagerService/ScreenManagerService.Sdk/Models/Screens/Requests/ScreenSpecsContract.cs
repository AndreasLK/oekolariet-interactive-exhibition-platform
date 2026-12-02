namespace ScreenManagerService.Sdk.Models.Screens.Requests;

/// <summary>
/// Wire hardware, display, and runtime metadata contract shared across SDK requests and responses.
/// </summary>
/// <remarks>
/// Every field is nullable so screens and administrators can supply partial hardware telemetry without overwriting
/// unreported attributes.
/// <para>
/// What we gain (Pros): Partial PATCH and heartbeat updates work without clobbering existing fields, and
/// <paramref name="MetadataJson"/> supports custom sensor metadata without SDK schema changes.
/// What we lose (Cons): Consumers must null-check every property and parse <paramref name="MetadataJson"/> manually.
/// </para>
/// </remarks>
/// <param name="ResolutionWidth">Horizontal display resolution in pixels, or <see langword="null"/> if unreported.</param>
/// <param name="ResolutionHeight">Vertical display resolution in pixels, or <see langword="null"/> if unreported.</param>
/// <param name="Orientation">Display orientation label (for example, <c>"Landscape"</c> or <c>"Portrait"</c>), or <see langword="null"/> if unreported.</param>
/// <param name="OsInfo">Operating system name and version string, or <see langword="null"/> if unreported.</param>
/// <param name="AppVersion">Running exhibition application version string, or <see langword="null"/> if unreported.</param>
/// <param name="MetadataJson">Optional free-form JSON string for custom hardware or sensor metadata, or <see langword="null"/> if absent.</param>
public sealed record ScreenSpecsContract(
        int? ResolutionWidth,
        int? ResolutionHeight,
        string? Orientation,
        string? OsInfo,
        string? AppVersion,
        string? MetadataJson);


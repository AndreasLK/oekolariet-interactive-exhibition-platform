namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Hardware, display, and runtime specifications for an exhibition screen.
/// </summary>
/// <remarks>
/// All fields are optional so screens and administrators can supply partial telemetry without clearing unknown attributes.
/// <para>
/// Non-standard boundary validation: Carries unvalidated primitives so <c>ScreenManagerService.Facade</c> stays free of
/// Domain references; domain invariants (positive pixel dimensions and max column lengths) are enforced when handlers
/// construct <c>ScreenSpecs</c>.
/// What we gain (Pros): Clean assembly boundary with no Domain leakage into Facade contracts.
/// What we lose (Cons): Invalid spec values are rejected at handler execution rather than DTO instantiation.
/// </para>
/// </remarks>
/// <param name="ResolutionWidth">Horizontal display resolution in pixels, or <see langword="null"/> if unreported.</param>
/// <param name="ResolutionHeight">Vertical display resolution in pixels, or <see langword="null"/> if unreported.</param>
/// <param name="Orientation">Display orientation label (for example, <c>"Landscape"</c> or <c>"Portrait"</c>), or <see langword="null"/> if unreported.</param>
/// <param name="OsInfo">Operating system name and version string, or <see langword="null"/> if unreported.</param>
/// <param name="AppVersion">Running exhibition application version string, or <see langword="null"/> if unreported.</param>
/// <param name="MetadataJson">Optional free-form JSON string carrying custom hardware or sensor metadata, or <see langword="null"/> if absent.</param>
public sealed record ScreenSpecsDto(
        int? ResolutionWidth,
        int? ResolutionHeight,
        string? Orientation,
        string? OsInfo,
        string? AppVersion,
        string? MetadataJson);


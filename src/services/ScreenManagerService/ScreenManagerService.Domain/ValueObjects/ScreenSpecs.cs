using ScreenManagerService.Domain.Common;
using ScreenManagerService.Domain.Exceptions;

namespace ScreenManagerService.Domain.ValueObjects;

/// <summary>
/// Captures hardware, display, and runtime metadata reported by an exhibition screen.
/// </summary>
/// <remarks>
/// Non-standard specification modeling: Combines strongly typed scalar properties (<see cref="ResolutionWidth"/>, <see cref="ResolutionHeight"/>, <see cref="Orientation"/>, <see cref="OsInfo"/>, <see cref="AppVersion"/>) with a bounded extensible JSON string (<see cref="MetadataJson"/>) inside an owned value object instead of storing all specs in an untyped JSON blob or normalizing every hardware attribute into separate tables.
/// <para>What we gain (Pros): First-class SQL columns for querying/filtering screen resolution and app versions alongside zero-migration extensibility for future kiosk telemetry via <see cref="MetadataJson"/>. What we lose (Cons): Fields nested inside <see cref="MetadataJson"/> are capped at <see cref="DomainConstants.MAX_METADATA_JSON_LENGTH"/> characters and are not validated for JSON syntax or indexed at the domain layer.</para>
/// </remarks>
public sealed record ScreenSpecs
{
        /// <summary>
        /// Initializes a new validated <see cref="ScreenSpecs"/> value object.
        /// </summary>
        /// <param name="resolutionWidth">Optional horizontal display resolution in pixels; must be positive when provided.</param>
        /// <param name="resolutionHeight">Optional vertical display resolution in pixels; must be positive when provided.</param>
        /// <param name="orientation">Optional display orientation label (e.g., <c>Landscape</c> or <c>Portrait</c>).</param>
        /// <param name="osInfo">Optional operating system and hardware summary string.</param>
        /// <param name="appVersion">Optional running exhibition application version string.</param>
        /// <param name="metadataJson">Optional extensible JSON metadata payload bounded by <see cref="DomainConstants.MAX_METADATA_JSON_LENGTH"/>.</param>
        /// <exception cref="DomainValidationException">Thrown when dimensions are non-positive or any string field exceeds its configured <see cref="DomainConstants"/> length limit.</exception>
        public ScreenSpecs(
                int? resolutionWidth,
                int? resolutionHeight,
                string? orientation,
                string? osInfo,
                string? appVersion,
                string? metadataJson)
        {
                // Validate numeric and length invariants before assigning or trimming properties so invalid specs never construct.
                ValidateDimensions(width: resolutionWidth, height: resolutionHeight);
                ValidateLength(value: orientation, maxLength: DomainConstants.MAX_ORIENTATION_LENGTH, fieldName: nameof(orientation));
                ValidateLength(value: osInfo, maxLength: DomainConstants.MAX_OS_INFO_LENGTH, fieldName: nameof(osInfo));
                ValidateLength(value: appVersion, maxLength: DomainConstants.MAX_APP_VERSION_LENGTH, fieldName: nameof(appVersion));
                ValidateLength(value: metadataJson, maxLength: DomainConstants.MAX_METADATA_JSON_LENGTH, fieldName: nameof(metadataJson));

                this.ResolutionWidth = resolutionWidth;
                this.ResolutionHeight = resolutionHeight;
                // Trim optional string telemetry so equality and persisted column values remain canonical.
                // Unlike Screen.NormalizeOptional, null stays null while blank inputs trim to empty strings when explicitly supplied.
                this.Orientation = orientation?.Trim();
                this.OsInfo = osInfo?.Trim();
                this.AppVersion = appVersion?.Trim();
                this.MetadataJson = metadataJson?.Trim();
        }

        /// <summary>Gets the horizontal display resolution in pixels, or <see langword="null"/> if unreported.</summary>
        public int? ResolutionWidth { get; }

        /// <summary>Gets the vertical display resolution in pixels, or <see langword="null"/> if unreported.</summary>
        public int? ResolutionHeight { get; }

        /// <summary>Gets the physical display orientation (e.g., <c>Landscape</c> or <c>Portrait</c>), or <see langword="null"/> if unreported.</summary>
        public string? Orientation { get; }

        /// <summary>Gets the operating system and hardware summary, or <see langword="null"/> if unreported.</summary>
        public string? OsInfo { get; }

        /// <summary>Gets the running exhibition application version, or <see langword="null"/> if unreported.</summary>
        public string? AppVersion { get; }

        /// <summary>Gets optional extensible JSON metadata for screen-specific telemetry not covered by typed properties.</summary>
        public string? MetadataJson { get; }

        /// <summary>
        /// Ensures any supplied display resolution dimensions are strictly positive integers.
        /// </summary>
        /// <param name="width">The optional horizontal pixel width.</param>
        /// <param name="height">The optional vertical pixel height.</param>
        /// <exception cref="DomainValidationException">Thrown when either <paramref name="width"/> or <paramref name="height"/> is zero or negative.</exception>
        private static void ValidateDimensions(int? width, int? height)
        {
                // Null dimensions are permitted (even individually) for partial enrollment/heartbeat payloads,
                // whereas any supplied dimension of zero or negative pixel count is always invalid.
                if (width is <= 0 || height is <= 0)
                {
                        throw new DomainValidationException(message: "Screen resolution dimensions must be positive integers.");
                }
        }

        /// <summary>
        /// Validates that an optional specification string does not exceed its persistence column ceiling after trimming.
        /// </summary>
        /// <param name="value">The raw optional string value to inspect.</param>
        /// <param name="maxLength">The maximum allowed character length.</param>
        /// <param name="fieldName">The parameter name included in validation error messages.</param>
        /// <exception cref="DomainValidationException">Thrown when the trimmed length of <paramref name="value"/> exceeds <paramref name="maxLength"/>.</exception>
        private static void ValidateLength(string? value, int maxLength, string fieldName)
        {
                // Measure length after trimming so incidental leading/trailing spaces do not trigger false length failures.
                if (value is not null && value.Trim().Length > maxLength)
                {
                        throw new DomainValidationException(message: $"'{fieldName}' exceeds maximum length of {maxLength}.");
                }
        }
}


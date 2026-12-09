using System.Globalization;
using ALKsPersonalUI.Indicators;
using ScreenManagerService.Sdk.Exceptions;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Web.Display;

/// <summary>
/// Maps <see cref="ScreenResponse"/> status fields, timestamps, specs, and SDK exceptions into display-ready strings
/// and <c>ALKsPersonalUI</c> <see cref="Pill.PillVariant"/> values.
/// </summary>
public static class ScreenStatusDisplayMapper
{
        private const string REGISTRATION_APPROVED = "Approved";
        private const string REGISTRATION_PENDING = "Pending";
        private const string REGISTRATION_REVOKED = "Revoked";
        private const string PRESENCE_ONLINE = "Online";
        private const string PRESENCE_OFFLINE = "Offline";
        private const string TIMESTAMP_FORMAT = "yyyy-MM-dd HH:mm:ss 'UTC'";
        private const string NEVER_REPORTED_TEXT = "Never";
        private const string UNSET_VALUE_TEXT = "—";

        /// <summary>
        /// Resolves the primary display title for a screen, falling back to <see cref="ScreenResponse.NodeId"/> when
        /// <see cref="ScreenResponse.Name"/> has not been assigned yet.
        /// </summary>
        /// <param name="screen">The screen response to format.</param>
        /// <returns>A non-empty display title.</returns>
        public static string ResolveDisplayTitle(ScreenResponse screen)
        {
                ArgumentNullException.ThrowIfNull(argument: screen);

                // Newly enrolled screens only require a hardware NodeId; Name is optional until configured by staff.
                return string.IsNullOrWhiteSpace(value: screen.Name)
                        ? screen.NodeId
                        : screen.Name;
        }

        /// <summary>
        /// Maps <see cref="ScreenResponse.RegistrationStatus"/> to a semantic <see cref="Pill.PillVariant"/>.
        /// </summary>
        /// <param name="registrationStatus">Raw registration status string from the API.</param>
        /// <returns>The matching <see cref="Pill.PillVariant"/>.</returns>
        public static Pill.PillVariant ResolveRegistrationVariant(string registrationStatus) =>
                registrationStatus switch
                {
                        REGISTRATION_APPROVED => Pill.PillVariant.Success,
                        REGISTRATION_PENDING => Pill.PillVariant.Warning,
                        REGISTRATION_REVOKED => Pill.PillVariant.Danger,
                        _ => Pill.PillVariant.Neutral
                };

        /// <summary>
        /// Maps <see cref="ScreenResponse.PresenceStatus"/> to a semantic <see cref="Pill.PillVariant"/>.
        /// </summary>
        /// <param name="presenceStatus">Raw presence status string from the API.</param>
        /// <returns>The matching <see cref="Pill.PillVariant"/>.</returns>
        public static Pill.PillVariant ResolvePresenceVariant(string presenceStatus) =>
                presenceStatus switch
                {
                        PRESENCE_ONLINE => Pill.PillVariant.Success,
                        PRESENCE_OFFLINE => Pill.PillVariant.Neutral,
                        _ => Pill.PillVariant.Neutral
                };

        /// <summary>
        /// Formats a nullable UTC timestamp with an explicit <c>UTC</c> suffix, returning <c>"Never"</c> when absent.
        /// </summary>
        /// <param name="timestamp">Optional UTC timestamp.</param>
        /// <returns>Formatted UTC timestamp or <c>"Never"</c>.</returns>
        public static string FormatTimestamp(DateTimeOffset? timestamp)
        {
                if (!timestamp.HasValue)
                {
                        return NEVER_REPORTED_TEXT;
                }

                // Format in UTC with InvariantCulture because WASM uses InvariantGlobalization to shrink bundle size.
                return timestamp.Value.ToUniversalTime().ToString(format: TIMESTAMP_FORMAT, formatProvider: CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Formats an optional text attribute, returning an em-dash placeholder when blank.
        /// </summary>
        /// <param name="value">Optional attribute text.</param>
        /// <returns>Trimmed value or <c>"—"</c>.</returns>
        public static string FormatOptionalText(string? value) =>
                string.IsNullOrWhiteSpace(value: value)
                        ? UNSET_VALUE_TEXT
                        : value.Trim();

        /// <summary>
        /// Formats reported display resolution, OS, and app version from <see cref="ScreenSpecsContract"/>.
        /// </summary>
        /// <param name="specs">Hardware and runtime specs reported by the screen.</param>
        /// <returns>Concise summary string for display inside a screen card.</returns>
        public static string FormatSpecsSummary(ScreenSpecsContract specs)
        {
                ArgumentNullException.ThrowIfNull(argument: specs);

                // Only show WxH when both dimensions are reported; half-populated resolutions read awkwardly.
                string resolution = specs.ResolutionWidth.HasValue && specs.ResolutionHeight.HasValue
                        ? $"{specs.ResolutionWidth.Value}x{specs.ResolutionHeight.Value}"
                        : UNSET_VALUE_TEXT;

                string osInfo = FormatOptionalText(value: specs.OsInfo);
                string appVersion = FormatOptionalText(value: specs.AppVersion);
                return $"{resolution} · OS: {osInfo} · App: {appVersion}";
        }

        /// <summary>
        /// Checks whether a screen is eligible for approval (<c>Pending</c> or <c>Revoked</c>).
        /// </summary>
        /// <param name="screen">The screen to inspect.</param>
        /// <returns><see langword="true"/> when the screen is not yet approved.</returns>
        public static bool CanApprove(ScreenResponse screen)
        {
                ArgumentNullException.ThrowIfNull(argument: screen);

                return !string.Equals(
                        a: screen.RegistrationStatus,
                        b: REGISTRATION_APPROVED,
                        comparisonType: StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Checks whether a screen is currently approved and eligible for revocation.
        /// </summary>
        /// <param name="screen">The screen to inspect.</param>
        /// <returns><see langword="true"/> when the screen is <c>Approved</c>.</returns>
        public static bool CanRevoke(ScreenResponse screen)
        {
                ArgumentNullException.ThrowIfNull(argument: screen);

                return string.Equals(
                        a: screen.RegistrationStatus,
                        b: REGISTRATION_APPROVED,
                        comparisonType: StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Extracts a concise user-facing error message from API or transport exceptions without leaking stack traces.
        /// </summary>
        /// <param name="exception">The caught exception.</param>
        /// <param name="operationLabel">Short verb phrase describing what failed (for example, <c>"load screens"</c>).</param>
        /// <returns>A readable error message suitable for toast notifications.</returns>
        public static string FormatErrorMessage(Exception exception, string operationLabel)
        {
                ArgumentNullException.ThrowIfNull(argument: exception);

                if (exception is ScreenManagerApiException apiEx)
                {
                        // Prefer structured RFC 7807 ProblemDetails fields returned by ScreenManagerService.Api.
                        string? detail = apiEx.ProblemDetails?.Detail ?? apiEx.ProblemDetails?.Title;
                        string reason = string.IsNullOrWhiteSpace(value: detail) ? apiEx.Message : detail;
                        return $"Failed to {operationLabel}: {reason}";
                }

                return $"Failed to {operationLabel}: {exception.Message}";
        }
}

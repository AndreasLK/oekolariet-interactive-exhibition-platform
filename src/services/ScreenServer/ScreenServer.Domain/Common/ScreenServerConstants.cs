namespace ScreenServer.Domain.Common;

/// <summary>
/// Centralizes protocol, filesystem, and domain validation constants for Screen Server.
/// </summary>
public static class ScreenServerConstants
{
        /// <summary>
        /// Configuration section name for Screen Server settings.
        /// </summary>
        public const string CONFIG_SECTION_NAME = "ScreenServer";

        /// <summary>
        /// Subdirectory name under the data root for committed UI packages.
        /// </summary>
        public const string PACKAGES_DIRECTORY_NAME = "packages";

        /// <summary>
        /// Subdirectory name under the data root for in-flight package staging.
        /// </summary>
        public const string STAGING_DIRECTORY_NAME = "staging";

        /// <summary>
        /// Subdirectory name inside each package folder for cached image binaries.
        /// </summary>
        public const string ASSETS_DIRECTORY_NAME = "assets";

        /// <summary>
        /// File name storing the raw, checksum-verified bundle payload.
        /// </summary>
        public const string RAW_BUNDLE_FILE_NAME = "bundle.json";

        /// <summary>
        /// File name storing the rewritten bundle projection with local asset URLs.
        /// </summary>
        public const string RESOLVED_BUNDLE_FILE_NAME = "resolved-bundle.json";

        /// <summary>
        /// Pointer file storing the currently active bundle checksum.
        /// </summary>
        public const string ACTIVE_POINTER_FILE_NAME = "active-package.txt";

        /// <summary>
        /// Temporary pointer file name used during atomic pointer replacement.
        /// </summary>
        public const string ACTIVE_POINTER_TEMP_FILE_NAME = "active-package.tmp";

        /// <summary>
        /// File name storing the persisted Screen Manager enrollment credentials.
        /// </summary>
        public const string SCREEN_IDENTITY_FILE_NAME = "screen-manager-identity.json";

        /// <summary>
        /// Temporary identity file name used for atomic credential persistence.
        /// </summary>
        public const string SCREEN_IDENTITY_TEMP_FILE_NAME = "screen-manager-identity.tmp";

        /// <summary>
        /// Default local path prefix for serving cached kiosk assets.
        /// </summary>
        public const string LOCAL_ASSET_ROUTE_PREFIX = "/api/screen/assets/";

        /// <summary>
        /// Separator used inside canonical publish-bundle checksum asset records (<c>{node}:{guid}:{sha256}</c>).
        /// </summary>
        // Must stay strictly identical to ContentService.Application.Common.ApplicationConstants.CHECKSUM_FIELD_SEPARATOR (':')
        // so kiosk PackageIntegrityVerifier computes the exact same SHA-256 digest as ContentService's PublishBundleChecksumCalculator.
        public const char CHECKSUM_FIELD_SEPARATOR = ':';

        /// <summary>
        /// Command type emitted by Screen Manager for UI bundle updates.
        /// </summary>
        public const string COMMAND_UPDATE_UI = "UpdateUi";

        /// <summary>
        /// Command type emitted by Screen Manager to force a kiosk view reload.
        /// </summary>
        public const string COMMAND_RELOAD = "Reload";

        /// <summary>
        /// Default maximum length for sanitized player names.
        /// </summary>
        public const int MAX_PLAYER_NAME_LENGTH = 24;

        /// <summary>
        /// Fallback display name when a player submits an empty or fully masked name.
        /// </summary>
        public const string DEFAULT_PLAYER_NAME = "Guest";

        /// <summary>
        /// Default leaderboard page size returned to the kiosk UI.
        /// </summary>
        public const int DEFAULT_LEADERBOARD_SIZE = 10;

        /// <summary>
        /// Default Hub timeout in seconds before failing over to the local Screen Highscore Service.
        /// </summary>
        public const int DEFAULT_HUB_TIMEOUT_SECONDS = 3;

        /// <summary>
        /// Default cooldown in seconds after a Hub failure before probing the Hub again.
        /// </summary>
        public const int DEFAULT_HUB_COOLDOWN_SECONDS = 10;

        /// <summary>
        /// Default heartbeat interval in seconds for Screen Manager polling.
        /// </summary>
        public const int DEFAULT_HEARTBEAT_INTERVAL_SECONDS = 10;

        /// <summary>
        /// Maximum allowed size in bytes for a single downloaded asset (25 MB).
        /// </summary>
        public const long MAX_ASSET_SIZE_BYTES = 25 * 1024 * 1024;
}


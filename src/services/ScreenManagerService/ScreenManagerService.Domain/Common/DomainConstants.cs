namespace ScreenManagerService.Domain.Common;

/// <summary>
/// Centralizes structural limits, formatting lengths, and default thresholds for <c>ScreenManagerService.Domain</c>.
/// </summary>
/// <remarks>
/// Non-standard constant centralization: Shares persistence-aligned field limits and protocol defaults directly from a static domain class rather than repeating literals across entities, value objects, and EF Core configurations.
/// <para>What we gain (Pros): Single source of truth for validation and schema bounds without runtime configuration lookups in pure domain methods. What we lose (Cons): Changing a limit requires updating and deploying the domain assembly alongside any matching database migration.</para>
/// </remarks>
public static class DomainConstants
{
        /// <summary>Maximum allowed length for a screen node identifier.</summary>
        /// <remarks>Matches the unique <c>NodeId</c> column width enforced by persistence.</remarks>
        public const int MAX_NODE_ID_LENGTH = 100;

        /// <summary>Maximum allowed length for a human-readable screen name.</summary>
        public const int MAX_NAME_LENGTH = 120;

        /// <summary>Maximum allowed length for a physical exhibition location description.</summary>
        public const int MAX_LOCATION_LENGTH = 200;

        /// <summary>Maximum length for an IPv4 or IPv6 address string.</summary>
        /// <remarks>Sized to 45 characters to accommodate full IPv6-mapped IPv4 addresses (e.g., <c>0000:0000:0000:0000:0000:ffff:192.168.100.228</c>).</remarks>
        public const int MAX_IP_ADDRESS_LENGTH = 45;

        /// <summary>Maximum length for a screen's directly reachable base URL.</summary>
        public const int MAX_BASE_URL_LENGTH = 512;

        /// <summary>Maximum length for a reported screen application version string.</summary>
        public const int MAX_APP_VERSION_LENGTH = 64;

        /// <summary>Maximum length for an operating system / hardware summary string.</summary>
        public const int MAX_OS_INFO_LENGTH = 128;

        /// <summary>Maximum length for a screen orientation label.</summary>
        public const int MAX_ORIENTATION_LENGTH = 32;

        /// <summary>Maximum length for extensible JSON metadata on screen specs.</summary>
        /// <remarks>Capped at 4000 characters to fit comfortably inside an indexed/bounded SQL Server <c>nvarchar(4000)</c> column without switching to <c>nvarchar(max)</c>.</remarks>
        public const int MAX_METADATA_JSON_LENGTH = 4000;

        /// <summary>Hexadecimal character length of a SHA-256 secret hash.</summary>
        /// <remarks>A 256-bit digest encodes to exactly 64 hexadecimal characters.</remarks>
        public const int SECRET_HASH_HEX_LENGTH = 64;

        /// <summary>Canonical colon-delimited MAC address length (<c>AA:BB:CC:DD:EE:FF</c>).</summary>
        /// <remarks>Represents 12 hexadecimal nibbles separated by 5 colons.</remarks>
        public const int MAC_ADDRESS_LENGTH = 17;

        /// <summary>Maximum length for a queued command type identifier.</summary>
        public const int MAX_COMMAND_TYPE_LENGTH = 100;

        /// <summary>Maximum length for an HTTP method name on forwarded commands.</summary>
        public const int MAX_HTTP_METHOD_LENGTH = 16;

        /// <summary>Maximum length for a relative target path on a screen API.</summary>
        public const int MAX_TARGET_PATH_LENGTH = 512;

        /// <summary>Maximum length for a command acknowledgment result message.</summary>
        /// <remarks>Oversized diagnostic messages reported by screens are truncated to this ceiling so acknowledgment never fails validation.</remarks>
        public const int MAX_RESULT_MESSAGE_LENGTH = 1000;

        /// <summary>Default time-to-live in seconds for queued off-LAN commands.</summary>
        /// <remarks>Applied automatically when a caller supplies a zero or negative TTL to <see cref="Entities.ScreenCommand.Create"/>.</remarks>
        public const int DEFAULT_COMMAND_TTL_SECONDS = 300;
}


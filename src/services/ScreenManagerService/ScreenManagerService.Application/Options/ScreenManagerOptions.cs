namespace ScreenManagerService.Application.Options;

/// <summary>
/// Configuration options governing heartbeat timeouts, background sweeps, command leases, internal auth, and request forwarding.
/// </summary>
/// <remarks>
/// Non-standard exhibition-first defaults: Enables <see cref="AllowPrivateNetworkForwarding"/> (<see langword="true"/>) and short
/// direct-push timeouts (<c>5s</c>) by default because exhibition screens normally sit on an internal museum LAN behind NAT or private subnets.
/// <para>
/// What we gain (Pros): Zero-config LAN forwarding for on-premise deployments while keeping bounded timeouts so offline screens fall back quickly to the SQL queue.
/// What we lose (Cons): Multi-tenant or untrusted internet-facing deployments must explicitly set <see cref="AllowPrivateNetworkForwarding"/> to <see langword="false"/> to enforce strict public-IP SSRF protection.
/// </para>
/// </remarks>
public sealed class ScreenManagerOptions
{
        /// <summary>Configuration section key (<c>"ScreenManager"</c>) bound from <c>appsettings.json</c> and environment variables.</summary>
        public const string SECTION_NAME = "ScreenManager";

        // Default timing thresholds balance fast offline detection against transient LAN hiccups on exhibition floors.
        // Note: Read queries evaluate effective presence immediately via HeartbeatTimeoutSeconds, whereas background
        // offline webhook sweeps detect expiration within at most HeartbeatTimeoutSeconds + HealthCheckIntervalSeconds.

        /// <summary>
        /// Gets or sets the elapsed time in seconds without a heartbeat before an approved screen is treated as offline.
        /// Defaults to <c>30</c> seconds.
        /// </summary>
        public int HeartbeatTimeoutSeconds { get; set; } = 30;

        /// <summary>
        /// Gets or sets the polling interval in seconds for the background offline-presence sweep worker.
        /// Defaults to <c>10</c> seconds.
        /// </summary>
        public int HealthCheckIntervalSeconds { get; set; } = 10;

        /// <summary>
        /// Gets or sets the HTTP request timeout in seconds for direct LAN forwarding before falling back to the command queue.
        /// Defaults to <c>5</c> seconds.
        /// </summary>
        public int DirectForwardTimeoutSeconds { get; set; } = 5;

        /// <summary>
        /// Gets or sets the default time-to-live (TTL) in seconds for queued off-LAN commands when the caller omits <c>TtlSeconds</c>.
        /// Defaults to <c>300</c> seconds (5 minutes).
        /// </summary>
        public int DefaultCommandTtlSeconds { get; set; } = 300;

        /// <summary>
        /// Gets or sets the lease duration in seconds before an unacknowledged dispatched command becomes eligible for redelivery on a subsequent heartbeat.
        /// Defaults to <c>30</c> seconds.
        /// </summary>
        public int CommandDispatchLeaseSeconds { get; set; } = 30;

        /// <summary>
        /// Gets or sets the maximum number of pending commands claimed and returned in a single heartbeat response.
        /// Defaults to <c>20</c>.
        /// </summary>
        public int MaxCommandsPerHeartbeat { get; set; } = 20;

        /// <summary>
        /// Gets or sets an optional webhook base URL notified by <see cref="Interfaces.IScreenStatusNotifier"/> when screens transition offline.
        /// </summary>
        public string? UiEditorBaseUrl { get; set; }

        /// <summary>
        /// Gets or sets an optional shared internal API key required by <c>/auth/validate</c> outside Development environments.
        /// </summary>
        public string? InternalApiKey { get; set; }

        /// <summary>
        /// Gets or sets whether loopback and RFC 1918 private-network target URLs are permitted for direct HTTP forwarding.
        /// Defaults to <see langword="true"/> for internal exhibition LANs.
        /// </summary>
        public bool AllowPrivateNetworkForwarding { get; set; } = true;
}


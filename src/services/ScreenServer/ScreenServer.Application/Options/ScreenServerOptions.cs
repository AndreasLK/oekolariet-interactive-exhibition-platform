namespace ScreenServer.Application.Options;

using ScreenServer.Domain.Common;

/// <summary>
/// Strongly typed runtime configuration for the Screen Server edge host.
/// </summary>
public sealed class ScreenServerOptions
{
        /// <summary>
        /// Gets or sets the stable node identifier used for Screen Manager enrollment.
        /// </summary>
        public string NodeId { get; set; } = "oekolariet-screen-01";

        /// <summary>
        /// Gets or sets the hardware MAC address reported to Screen Manager and Highscore Service.
        /// </summary>
        public string MacAddress { get; set; } = "02:42:AC:11:00:10";

        /// <summary>
        /// Gets or sets the human-readable kiosk name.
        /// </summary>
        public string ScreenName { get; set; } = "Exhibition Kiosk 01";

        /// <summary>
        /// Gets or sets the physical exhibition zone or gallery location.
        /// </summary>
        public string Location { get; set; } = "Main Gallery";

        /// <summary>
        /// Gets or sets the reported Screen Server application version.
        /// </summary>
        public string AppVersion { get; set; } = "1.0.0";

        /// <summary>
        /// Gets or sets the persistent local directory for packages, assets, and screen credentials.
        /// </summary>
        public string DataDirectory { get; set; } = "data";

        /// <summary>
        /// Gets or sets the Reverse Proxy base URL for Screen Manager Service.
        /// </summary>
        public string ScreenManagerProxyBaseUrl { get; set; } = "http://localhost:5290";

        /// <summary>
        /// Gets or sets the Reverse Proxy base URL for the central Hub Highscore Service.
        /// </summary>
        public string HighscoreHubProxyBaseUrl { get; set; } = "http://localhost:5280";

        /// <summary>
        /// Gets or sets the local offline Screen Highscore Service base URL.
        /// </summary>
        public string LocalHighscoreBaseUrl { get; set; } = "http://localhost:5281";

        /// <summary>
        /// Gets or sets the Hub request timeout in seconds before failing over to the local Screen Highscore Service.
        /// </summary>
        public int HubTimeoutSeconds { get; set; } = ScreenServerConstants.DEFAULT_HUB_TIMEOUT_SECONDS;

        /// <summary>
        /// Gets or sets the cooldown in seconds after a Hub failure before retrying the Hub.
        /// </summary>
        public int HubFailureCooldownSeconds { get; set; } = ScreenServerConstants.DEFAULT_HUB_COOLDOWN_SECONDS;

        /// <summary>
        /// Gets or sets the heartbeat interval in seconds against Screen Manager Service.
        /// </summary>
        public int HeartbeatIntervalSeconds { get; set; } = ScreenServerConstants.DEFAULT_HEARTBEAT_INTERVAL_SECONDS;

        /// <summary>
        /// Gets or sets whether to seed a built-in sample UI package on startup when no active package exists.
        /// </summary>
        public bool SeedSamplePackageOnStartup { get; set; } = true;

        /// <summary>
        /// Gets or sets the default exhibition game identifier used when a UI command omits <c>gameId</c>.
        /// </summary>
        public Guid DefaultGameId { get; set; } = Guid.Parse(input: "11111111-1111-1111-1111-111111111111");

        private const int DEFAULT_KIOSK_PORT = 5295;

        /// <summary>
        /// Gets or sets the HTTP port where this screen's Kiosk UI is exposed on the host.
        /// Reported to Screen Manager so admin/phone UIs can build a clickable kiosk URL.
        /// </summary>
        public int KioskPort { get; set; } = DEFAULT_KIOSK_PORT;

        /// <summary>
        /// Gets or sets an optional explicit base URL for the Kiosk UI (overrides <see cref="KioskPort"/> + observed IP).
        /// </summary>
        public string? KioskBaseUrl { get; set; }

        /// <summary>
        /// Gets or sets the configurable list of blocked words masked by the kiosk player-name sanitizer.
        /// </summary>
        public string[] BlockedWords { get; set; } =
        [
                "fuck",
                "shit",
                "bitch",
                "asshole",
                "idiot",
                "cunt",
                "dick"
        ];
}


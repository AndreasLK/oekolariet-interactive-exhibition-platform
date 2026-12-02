namespace ScreenManagerService.Api.Common;

/// <summary>
/// Centralizes API configuration keys, policy names, HTTP header names, and versioned route prefixes for
/// <c>ScreenManagerService.Api</c>.
/// </summary>
public static class ApiConstants
{
        /// <summary>
        /// Named CORS policy applied to all browser-facing endpoints and re-applied by <see cref="ExceptionHandling.GlobalExceptionHandler"/>.
        /// </summary>
        public const string CORS_POLICY_NAME = "ScreenManagerCorsPolicy";

        /// <summary>
        /// Configuration section key holding the array of permitted CORS origin URLs for Blazor WASM and reverse proxies.
        /// </summary>
        public const string CORS_ALLOWED_ORIGINS_KEY = "Cors:AllowedOrigins";

        /// <summary>
        /// Configuration key specifying an optional reverse-proxy URL path base prefix (for example <c>/screens</c>).
        /// </summary>
        public const string PATH_BASE_KEY = "PathBase";

        /// <summary>
        /// Boolean configuration key controlling whether EF Core migrations run automatically at application startup.
        /// </summary>
        public const string AUTO_MIGRATE_KEY = "Database:AutoMigrate";

        /// <summary>
        /// HTTP request header name carrying the shared secret validated by <see cref="InternalApiKeyFilter"/>.
        /// </summary>
        public const string INTERNAL_API_KEY_HEADER = "X-Internal-Api-Key";

        /// <summary>
        /// Versioned route prefix shared by screen registry, heartbeat, command, and asset proxy endpoint groups.
        /// </summary>
        public const string SCREENS_ROUTE_PREFIX = "/api/v{version:apiVersion}/screens";

        /// <summary>
        /// Versioned route prefix for service health probe endpoints.
        /// </summary>
        public const string HEALTH_ROUTE_PREFIX = "/api/v{version:apiVersion}/health";
}


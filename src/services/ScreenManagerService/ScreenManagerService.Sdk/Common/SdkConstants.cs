using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScreenManagerService.Sdk.Common;

/// <summary>
/// Shared protocol constants, buffer caps, and JSON serialization settings for <c>ScreenManagerService.Sdk</c>.
/// </summary>
public static class SdkConstants
{
        /// <summary>Default configuration section name for <see cref="Clients.ScreenManagerClientOptions"/> (<c>"ScreenManagerClient"</c>).</summary>
        public const string CONFIG_SECTION_NAME = "ScreenManagerClient";

        /// <summary>
        /// Maximum number of UTF-8 bytes read from an error response body (16 KiB) when constructing
        /// <see cref="Exceptions.ScreenManagerApiException"/> diagnostics.
        /// </summary>
        /// <remarks>
        /// Capping diagnostic reads at 16 KiB keeps allocations well below the 85 KB Large Object Heap (LOH) threshold
        /// even if an upstream reverse proxy returns a multi-megabyte HTML error page.
        /// </remarks>
        public const int MAX_ERROR_BODY_BYTES = 16 * 1024;

        /// <summary>Default per-request HTTP client timeout in seconds (<c>15</c>).</summary>
        public const int DEFAULT_REQUEST_TIMEOUT_SECONDS = 15;

        /// <summary>
        /// HTTP header name used to pass optional internal API keys to <c>POST /api/v1/screens/auth/validate</c>.
        /// </summary>
        /// <remarks>
        /// Security boundary: reserved strictly for trusted server-to-server callers (such as <c>ContentService</c>).
        /// Never embed or transmit this key from browser-hosted Blazor WebAssembly clients.
        /// </remarks>
        public const string INTERNAL_API_KEY_HEADER = "X-Internal-Api-Key";

        /// <summary>
        /// Shared JSON serializer options matching <c>ScreenManagerService.Api</c> (<see cref="JsonSerializerDefaults.Web"/>
        /// camelCase property naming with <see cref="JsonIgnoreCondition.WhenWritingNull"/>).
        /// </summary>
        /// <remarks>
        /// Reused as a singleton to avoid per-request <see cref="JsonSerializerOptions"/> reflection metadata caching
        /// overhead.
        /// <para>
        /// Pros: Guarantees wire compatibility with <c>ScreenManagerService.Api</c> and omits <see langword="null"/>
        /// optional fields in PATCH/request payloads. Cons: Callers cannot mutate options per call, and explicit
        /// <see langword="null"/> values are suppressed rather than serialized as JSON <c>null</c>.
        /// </para>
        /// </remarks>
        public static readonly JsonSerializerOptions JSON_SERIALIZER_OPTIONS = new JsonSerializerOptions(defaults: JsonSerializerDefaults.Web)
        {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
}


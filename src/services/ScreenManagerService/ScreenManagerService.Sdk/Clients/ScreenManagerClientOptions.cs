using ScreenManagerService.Sdk.Common;

namespace ScreenManagerService.Sdk.Clients;

/// <summary>
/// Configuration options for <see cref="ScreenManagerClient"/> and its underlying Refit <see cref="HttpClient"/>.
/// </summary>
/// <remarks>
/// Typically bound from the <c>"ScreenManagerClient"</c> configuration section via
/// <see cref="DependencyInjection.AddScreenManagerClient(Microsoft.Extensions.DependencyInjection.IServiceCollection, Microsoft.Extensions.Configuration.IConfiguration)"/>
/// and validated eagerly on host startup by <see cref="ScreenManagerClientOptionsValidator"/>.
/// </remarks>
public sealed class ScreenManagerClientOptions
{
        /// <summary>
        /// Gets or sets the absolute HTTP or HTTPS base URL of <c>ScreenManagerService.Api</c>
        /// (for example, <c>https://screens.internal</c>).
        /// </summary>
        /// <remarks>
        /// Bound as a <see cref="string"/> rather than <see cref="Uri"/> so configuration binding never throws an opaque
        /// binder exception; <see cref="ScreenManagerClientOptionsValidator"/> validates HTTP/HTTPS scheme rules at boot.
        /// </remarks>
        public string BaseAddress { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the per-request HTTP timeout in seconds. Must be greater than zero; defaults to
        /// <see cref="SdkConstants.DEFAULT_REQUEST_TIMEOUT_SECONDS"/> (15 seconds).
        /// </summary>
        public int RequestTimeoutSeconds { get; set; } = SdkConstants.DEFAULT_REQUEST_TIMEOUT_SECONDS;

        /// <summary>
        /// Gets or sets the optional shared internal API key sent via the <c>X-Internal-Api-Key</c> header when calling
        /// <see cref="IScreenManagerClient.ValidateTokenAsync"/>.
        /// </summary>
        /// <remarks>
        /// Required in non-Development server-to-server deployments (such as <c>ContentService</c>).
        /// Security warning: leave <see langword="null"/> in browser-hosted Blazor WebAssembly clients because anything
        /// in WASM <c>appsettings.json</c> or compiled assemblies is publicly readable in the user's browser.
        /// </remarks>
        public string? InternalApiKey { get; set; }
}


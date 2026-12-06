namespace ScreenServer.Kiosk.Services;

using System.Net.Http.Json;
using ScreenServer.Kiosk.Models;

/// <summary>
/// Communicates with the local Screen Server host API over localhost HTTP without exposing upstream secrets.
/// </summary>
/// <remarks>
/// Trade-off: Acts as a strict same-origin BFF client for Blazor WebAssembly.
/// Gain: <c>ScreenManagerService</c> bearer credentials and internal Hub proxy URLs never reach the browser.
/// Loss: Kiosk actions make one local loopback hop through <c>ScreenServer.Api</c>.
/// </remarks>
public sealed class KioskBackendClient
{
        private readonly HttpClient _httpClient;

        /// <summary>
        /// Initializes a new instance of <see cref="KioskBackendClient"/>.
        /// </summary>
        /// <param name="httpClient">Same-origin HTTP client configured for the Screen Server host.</param>
        public KioskBackendClient(HttpClient httpClient)
        {
                ArgumentNullException.ThrowIfNull(argument: httpClient);
                this._httpClient = httpClient;
        }

        /// <summary>
        /// Fetches the currently active UI package from the local host.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The active package snapshot, or null if none is loaded yet.</returns>
        public async Task<KioskPackageSnapshot?> GetActivePackageAsync(CancellationToken cancellationToken)
        {
                using HttpResponseMessage response = await this._httpClient.GetAsync(
                        requestUri: "/api/screen/package/active",
                        cancellationToken: cancellationToken);

                // 404 is expected on first boot before ScreenManager pushes a package (or when seeding is disabled).
                if (!response.IsSuccessStatusCode)
                {
                        return null;
                }

                return await response.Content.ReadFromJsonAsync<KioskPackageSnapshot>(cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Polls the live operational status (Hub offline flag and active package version).
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The current status snapshot, or null on transient failure.</returns>
        public async Task<KioskStatusSnapshot?> GetStatusAsync(CancellationToken cancellationToken)
        {
                return await this._httpClient.GetFromJsonAsync<KioskStatusSnapshot>(
                        requestUri: "/api/screen/status",
                        cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Dispatches a <c>JsonUiHostCommand</c> to the Screen Server host and returns state/data-source updates.
        /// </summary>
        /// <param name="request">Host command payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Host-resolved state updates and data sources.</returns>
        public async Task<KioskHostCommandResponse?> DispatchHostCommandAsync(
                KioskHostCommandRequest request,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: request);

                // Let non-2xx responses throw so the UI/caller notices unexpected backend command failures.
                using HttpResponseMessage response = await this._httpClient.PostAsJsonAsync(
                        requestUri: "/api/screen/commands/dispatch",
                        value: request,
                        cancellationToken: cancellationToken);
                response.EnsureSuccessStatusCode();

                return await response.Content.ReadFromJsonAsync<KioskHostCommandResponse>(cancellationToken: cancellationToken);
        }
}


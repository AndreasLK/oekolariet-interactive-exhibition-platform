namespace ScreenServer.Infrastructure.Highscore;

using System.Net;
using ScreenServer.Application.Interfaces.Highscore;

/// <summary>
/// Intercepts primary Hub HTTP calls inside <c>HighscoreServiceClient</c> to maintain live
/// <see cref="IHubConnectivityState"/> and fast-fail during active outage cooldowns.
/// </summary>
/// <remarks>
/// NON-STANDARD DECISION: Uses a timed cooldown circuit-breaker instead of letting every visitor wait for
/// <c>HubTimeoutSeconds</c> on every request during an exhibition Wi-Fi outage.
/// Gain: Immediate local SQLite failover and live offline UI state.
/// Loss: Hub recovery is noticed only after <c>HubFailureCooldownSeconds</c> expires.
/// </remarks>
public sealed class HubConnectivityHandler : DelegatingHandler
{
        private readonly IHubConnectivityState _connectivityState;

        /// <summary>
        /// Initializes a new instance of <see cref="HubConnectivityHandler"/>.
        /// </summary>
        /// <param name="connectivityState">Shared Hub connectivity state tracker.</param>
        public HubConnectivityHandler(IHubConnectivityState connectivityState)
        {
                ArgumentNullException.ThrowIfNull(argument: connectivityState);
                this._connectivityState = connectivityState;
        }

        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: request);

                // Fast-fail during cooldown so HighscoreServiceClient routes immediately to the local Screen fallback.
                if (this._connectivityState.IsInFailureCooldown())
                {
                        throw new HttpRequestException(
                                message: "Central Highscore Hub is in failure cooldown; routing to local Screen fallback.");
                }

                try
                {
                        HttpResponseMessage response = await base.SendAsync(
                                request: request,
                                cancellationToken: cancellationToken);

                        // Treat any 5xx Hub response as an outage so cooldown protects the kiosk from repeated slow timeouts.
                        if ((int)response.StatusCode >= (int)HttpStatusCode.InternalServerError)
                        {
                                this._connectivityState.MarkOffline();
                        }
                        else
                        {
                                // Any non-5xx response (including 2xx/4xx) proves the Hub is reachable again.
                                this._connectivityState.MarkOnline();
                        }

                        return response;
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                {
                        // Transport failures and HubTimeoutSeconds cancellations both mark the Hub offline before HighscoreServiceClient retries locally.
                        this._connectivityState.MarkOffline();
                        throw;
                }
        }
}


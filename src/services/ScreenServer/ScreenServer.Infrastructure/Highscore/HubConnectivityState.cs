namespace ScreenServer.Infrastructure.Highscore;

using Microsoft.Extensions.Options;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Options;

/// <summary>
/// Tracks live reachability of the central Hub Highscore Service and enforces a short failure cooldown
/// to prevent repeated 3-second timeouts during an outage.
/// </summary>
public sealed class HubConnectivityState : IHubConnectivityState
{
        private readonly IOptions<ScreenServerOptions> _options;
        private readonly TimeProvider _timeProvider;
        /// <summary>
        /// Thread-safe synchronization gate protecting <see cref="_isOffline"/> and <see cref="_lastFailureUtc"/> across concurrent HTTP calls.
        /// </summary>
        private readonly Lock _syncLock = new();

        private bool _isOffline;
        private DateTimeOffset? _lastFailureUtc;

        /// <summary>
        /// Initializes a new instance of <see cref="HubConnectivityState"/>.
        /// </summary>
        /// <param name="options">Screen Server options providing the cooldown duration.</param>
        /// <param name="timeProvider">Clock provider for deterministic testing.</param>
        public HubConnectivityState(IOptions<ScreenServerOptions> options, TimeProvider timeProvider)
        {
                ArgumentNullException.ThrowIfNull(argument: options);
                ArgumentNullException.ThrowIfNull(argument: timeProvider);

                this._options = options;
                this._timeProvider = timeProvider;
        }

        /// <inheritdoc />
        public bool IsOffline
        {
                get
                {
                        lock (this._syncLock)
                        {
                                return this._isOffline;
                        }
                }
        }

        /// <inheritdoc />
        public DateTimeOffset? LastFailureUtc
        {
                get
                {
                        lock (this._syncLock)
                        {
                                return this._lastFailureUtc;
                        }
                }
        }

        /// <inheritdoc />
        public bool IsInFailureCooldown()
        {
                lock (this._syncLock)
                {
                        if (!this._isOffline || this._lastFailureUtc is null)
                        {
                                return false;
                        }

                        // Stay in cooldown until HubFailureCooldownSeconds elapses so the next probe retries the Hub automatically.
                        TimeSpan cooldown = TimeSpan.FromSeconds(seconds: this._options.Value.HubFailureCooldownSeconds);
                        return this._timeProvider.GetUtcNow() - this._lastFailureUtc.Value < cooldown;
                }
        }

        /// <inheritdoc />
        public void MarkOnline()
        {
                lock (this._syncLock)
                {
                        this._isOffline = false;
                }
        }

        /// <inheritdoc />
        public void MarkOffline()
        {
                lock (this._syncLock)
                {
                        this._isOffline = true;
                        this._lastFailureUtc = this._timeProvider.GetUtcNow();
                }
        }
}


namespace ScreenServer.Application.Interfaces.Highscore;

/// <summary>
/// Tracks live reachability of the central Hub Highscore Service across failover calls.
/// </summary>
public interface IHubConnectivityState
{
        /// <summary>
        /// Gets whether the central Hub is currently considered offline.
        /// </summary>
        public bool IsOffline { get; }

        /// <summary>
        /// Gets the UTC timestamp of the most recent Hub communication failure, if any.
        /// </summary>
        public DateTimeOffset? LastFailureUtc { get; }

        /// <summary>
        /// Returns true while the Hub is within the post-failure cooldown window.
        /// </summary>
        /// <returns>True if the cooldown window is active; otherwise false.</returns>
        public bool IsInFailureCooldown();

        /// <summary>
        /// Marks the Hub as reachable and clears any active failure state.
        /// </summary>
        public void MarkOnline();

        /// <summary>
        /// Marks the Hub as offline and starts the failure cooldown timer.
        /// </summary>
        public void MarkOffline();
}


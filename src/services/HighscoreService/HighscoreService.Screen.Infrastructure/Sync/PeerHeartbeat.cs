namespace HighscoreService.Screen.Infrastructure.Sync
{
        /// <summary>
        /// JSON payload broadcast over UDP to advertise a Screen API's presence and sync progress.
        /// </summary>
        /// <param name="NodeId">Unique screen node identifier.</param>
        /// <param name="ApiBaseUrl">Optional reachable HTTP base URL of the screen's API.</param>
        /// <param name="LatestSequence">Highest local sync sequence on the advertising screen.</param>
        /// <param name="ApiPort">Optional HTTP port used with the UDP sender's source IP when <paramref name="ApiBaseUrl"/> is omitted or loopback.</param>
        internal sealed record PeerHeartbeat(
                string NodeId,
                string ApiBaseUrl,
                long LatestSequence,
                int? ApiPort = null);
}


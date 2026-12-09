namespace ScreenServer.Application.Interfaces.Highscore;

/// <summary>
/// Queries ranked leaderboard rows for binding into <c>JsonUiRenderer.DataSources</c>.
/// </summary>
public interface ILeaderboardQueryService
{
        /// <summary>
        /// Loads the top ranked entries for <paramref name="gameId"/>.
        /// </summary>
        /// <param name="gameId">The target exhibition game identifier.</param>
        /// <param name="lastHours">Optional EditorService-configured rolling window length in hours.</param>
        /// <param name="pageSize">Optional EditorService-configured scoreboard entry limit (defaults when omitted).</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of dictionary rows ready for <c>DataSources</c> binding.</returns>
        public Task<IReadOnlyList<IReadOnlyDictionary<string, object>>> LoadLeaderboardAsync(
                Guid gameId,
                int? lastHours,
                int? pageSize,
                CancellationToken cancellationToken);

        /// <summary>
        /// Loads the top ranked entries for <paramref name="gameId"/> using the upstream default window.
        /// </summary>
        /// <param name="gameId">The target exhibition game identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of dictionary rows ready for <c>DataSources</c> binding.</returns>
        public Task<IReadOnlyList<IReadOnlyDictionary<string, object>>> LoadLeaderboardAsync(
                Guid gameId,
                CancellationToken cancellationToken) =>
                this.LoadLeaderboardAsync(gameId: gameId, lastHours: null, pageSize: null, cancellationToken: cancellationToken);
}


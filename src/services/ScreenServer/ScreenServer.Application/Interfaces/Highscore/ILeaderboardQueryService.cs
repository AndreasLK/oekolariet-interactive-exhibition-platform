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
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of dictionary rows ready for <c>DataSources</c> binding.</returns>
        public Task<IReadOnlyList<IReadOnlyDictionary<string, object>>> LoadLeaderboardAsync(
                Guid gameId,
                CancellationToken cancellationToken);
}


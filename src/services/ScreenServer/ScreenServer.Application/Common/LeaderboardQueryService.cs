namespace ScreenServer.Application.Common;

using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Domain.Common;

/// <summary>
/// Queries ranked leaderboard entries from Highscore Service and formats them for <c>DataSources</c>.
/// </summary>
public sealed class LeaderboardQueryService : ILeaderboardQueryService
{
        private readonly IHighscoreServiceClient _highscoreClient;

        /// <summary>
        /// Initializes a new instance of <see cref="LeaderboardQueryService"/>.
        /// </summary>
        /// <param name="highscoreClient">Resilient Highscore Service SDK client.</param>
        public LeaderboardQueryService(IHighscoreServiceClient highscoreClient)
        {
                ArgumentNullException.ThrowIfNull(argument: highscoreClient);
                this._highscoreClient = highscoreClient;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<IReadOnlyDictionary<string, object>>> LoadLeaderboardAsync(
                Guid gameId,
                int? lastHours,
                int? pageSize,
                CancellationToken cancellationToken)
        {
                // Query the top N entries; HighscoreServiceClient automatically fails over to the local SQLite node if the Hub is down.
                PagedHighscoreResponse page = await this._highscoreClient.QueryAsync(
                        query: new HighscoreQueryRequest(
                                GameId: gameId,
                                LastHours: lastHours,
                                Page: 1,
                                PageSize: pageSize ?? ScreenServerConstants.DEFAULT_LEADERBOARD_SIZE),
                        cancellationToken: cancellationToken);

                // Flatten entries into camelCase dictionaries expected by JsonUiRenderer.DataSources["leaderboard"].
                return page.Items
                        .Select(selector: static (item, index) => (IReadOnlyDictionary<string, object>)new Dictionary<string, object>(comparer: StringComparer.Ordinal)
                        {
                                ["rank"] = index + 1,
                                ["name"] = item.Name ?? ScreenServerConstants.DEFAULT_PLAYER_NAME,
                                ["age"] = item.Age ?? 0,
                                ["score"] = item.Score,
                                ["playedAtUtc"] = item.PlayedAtUtc
                        })
                        .ToList();
        }
}


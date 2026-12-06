namespace ScreenServer.Tests.TestDoubles;

using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using HighscoreService.Sdk.Models.Statistics.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;

/// <summary>
/// Capturing <see cref="IHighscoreServiceClient"/> test double recording the last submitted request.
/// </summary>
public sealed class CapturingHighscoreServiceClient : IHighscoreServiceClient
{
        /// <summary>
        /// Gets the most recent <see cref="RecordHighscoreRequest"/> passed to <see cref="RecordAsync"/>.
        /// </summary>
        public RecordHighscoreRequest? LastRecordedRequest { get; private set; }

        /// <summary>
        /// Gets the most recent <see cref="HighscoreQueryRequest"/> passed to <see cref="QueryAsync"/>.
        /// </summary>
        public HighscoreQueryRequest? LastQueryRequest { get; private set; }

        /// <inheritdoc />
        public Task<HighscoreResponse> RecordAsync(
                RecordHighscoreRequest request,
                CancellationToken cancellationToken = default)
        {
                this.LastRecordedRequest = request;
                return Task.FromResult(result: new HighscoreResponse(
                        Id: Guid.CreateVersion7(),
                        Name: request.Name,
                        Age: request.Age,
                        Score: request.Score,
                        SenderMacAddress: request.SenderMacAddress,
                        GameId: request.GameId,
                        PlayedAtUtc: DateTimeOffset.UtcNow,
                        RankingAtTimeOfScoring: 1,
                        IsTimedOut: request.IsTimedOut));
        }

        /// <inheritdoc />
        public Task<PagedHighscoreResponse> QueryAsync(
                HighscoreQueryRequest query,
                CancellationToken cancellationToken = default)
        {
                this.LastQueryRequest = query;
                return Task.FromResult(result: new PagedHighscoreResponse(
                        Items: [],
                        TotalCount: 0,
                        Page: query.Page,
                        PageSize: query.PageSize));
        }

        /// <inheritdoc />
        public Task<HighscoreStatisticsResponse> GetStatisticsAsync(
                HighscoreQueryRequest query,
                CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

        /// <inheritdoc />
        public Task<GameAnalyticsResponse> GetGameAnalyticsAsync(
                Guid gameId,
                GameAnalyticsQueryRequest query,
                CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

        /// <inheritdoc />
        public Task<TopRankSummaryResponse> GetTopRankSummaryAsync(
                Guid gameId,
                int topN,
                TopRankSummaryQueryRequest? query = null,
                CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

        /// <inheritdoc />
        public Task DeleteByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

        /// <inheritdoc />
        public Task DeleteByGameIdAsync(Guid gameId, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;
}


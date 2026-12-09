namespace ScreenServer.Tests.TestDoubles;

using System.Collections.Concurrent;
using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using HighscoreService.Sdk.Models.Statistics.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;

/// <summary>
/// In-memory <see cref="IHighscoreServiceClient"/> double used by end-to-end Screen Server API tests.
/// </summary>
public sealed class StubHighscoreServiceClient : IHighscoreServiceClient
{
        private readonly ConcurrentQueue<HighscoreResponse> _scores = new();

        /// <inheritdoc />
        public Task<HighscoreResponse> RecordAsync(
                RecordHighscoreRequest request,
                CancellationToken cancellationToken = default)
        {
                // Compute a simple descending rank among already recorded entries for deterministic assertions.
                int higherScores = this._scores.Count(predicate: existing => existing.Score > request.Score);

                HighscoreResponse recorded = new(
                        Id: request.Id ?? Guid.CreateVersion7(),
                        Name: request.Name,
                        Age: request.Age,
                        Score: request.Score,
                        SenderMacAddress: request.SenderMacAddress,
                        GameId: request.GameId,
                        PlayedAtUtc: request.PlayedAtUtc ?? DateTimeOffset.UtcNow,
                        RankingAtTimeOfScoring: higherScores + 1,
                        IsTimedOut: request.IsTimedOut);

                this._scores.Enqueue(item: recorded);
                return Task.FromResult(result: recorded);
        }

        /// <inheritdoc />
        public Task<PagedHighscoreResponse> QueryAsync(
                HighscoreQueryRequest query,
                CancellationToken cancellationToken = default)
        {
                List<HighscoreResponse> ordered = [.. this._scores
                        .Where(predicate: entry => !query.GameId.HasValue || entry.GameId == query.GameId.Value)
                        .OrderByDescending(keySelector: static entry => entry.Score)];

                return Task.FromResult(result: new PagedHighscoreResponse(
                        Items: ordered,
                        TotalCount: ordered.Count,
                        Page: query.Page,
                        PageSize: query.PageSize));
        }

        /// <inheritdoc />
        public Task<HighscoreStatisticsResponse> GetStatisticsAsync(
                HighscoreQueryRequest query,
                CancellationToken cancellationToken = default)
        {
                List<HighscoreResponse> matching = [.. this._scores
                        .Where(predicate: entry => !query.GameId.HasValue || entry.GameId == query.GameId.Value)];

                int totalPlays = matching.Count;
                double averageScore = totalPlays == 0 ? 0 : matching.Average(selector: static entry => entry.Score);
                int maxScore = totalPlays == 0 ? 0 : matching.Max(selector: static entry => entry.Score);
                int minScore = totalPlays == 0 ? 0 : matching.Min(selector: static entry => entry.Score);

                return Task.FromResult(result: new HighscoreStatisticsResponse(
                        GeneratedAtUtc: DateTimeOffset.UtcNow,
                        TotalPlays: totalPlays,
                        CompletedPlays: totalPlays,
                        TimedOutPlays: 0,
                        UnnamedPlays: 0,
                        AbandonedPlays: 0,
                        CompletionRatePercent: totalPlays == 0 ? 0 : 100,
                        AbandonmentRatePercent: 0,
                        AverageScore: averageScore,
                        MedianScore: averageScore,
                        MinScore: minScore,
                        MaxScore: maxScore,
                        Percentile90Score: maxScore,
                        RankDistribution: new RankDistributionResponse(
                                RankedPlayCount: totalPlays,
                                Top1Count: totalPlays > 0 ? 1 : 0,
                                Top3Count: totalPlays,
                                Top10Count: totalPlays,
                                Top1RatePercent: totalPlays == 0 ? 0 : 100,
                                Top10RatePercent: totalPlays == 0 ? 0 : 100,
                                AverageRank: totalPlays == 0 ? null : 1),
                        AgeBrackets: [],
                        HourlyTrend: [],
                        PerGame: [],
                        PerScreen: []));
        }

        /// <inheritdoc />
        public Task<GameAnalyticsResponse> GetGameAnalyticsAsync(
                Guid gameId,
                GameAnalyticsQueryRequest query,
                CancellationToken cancellationToken = default)
        {
                return Task.FromResult(result: new GameAnalyticsResponse(
                        GameId: gameId,
                        FromUtc: query.From,
                        ToUtc: query.To,
                        MinAge: query.MinAge,
                        MaxAge: query.MaxAge,
                        MaxScore: query.MaxScore,
                        TotalPlays: 0,
                        Top10Count: 0,
                        Top10Percent: 0,
                        FirstPlaceCount: 0,
                        FirstPlacePercent: 0,
                        MaxScoreCount: 0,
                        MaxScorePercent: 0,
                        AverageScore: 0,
                        BelowZeroCount: 0,
                        AboveMaxScoreCount: 0,
                        ScoreDistribution: [],
                        ItemStatistics: [],
                        AgeGroups: []));
        }

        /// <inheritdoc />
        public Task<TopRankSummaryResponse> GetTopRankSummaryAsync(
                Guid gameId,
                int topN,
                TopRankSummaryQueryRequest? query = null,
                CancellationToken cancellationToken = default)
        {
                return Task.FromResult(result: new TopRankSummaryResponse(
                        GameId: gameId,
                        TopN: topN,
                        FromUtc: query?.From,
                        ToUtc: query?.To,
                        MinAge: query?.MinAge,
                        MaxAge: query?.MaxAge,
                        TotalPlays: 0,
                        WithinTopNCount: 0,
                        WithinTopNPercent: 0,
                        OutsideTopNCount: 0,
                        OutsideTopNPercent: 0,
                        FirstPlaceCount: 0,
                        FirstPlacePercent: 0));
        }

        /// <inheritdoc />
        public Task DeleteByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
                return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task DeleteByGameIdAsync(Guid gameId, CancellationToken cancellationToken = default)
        {
                return Task.CompletedTask;
        }
}


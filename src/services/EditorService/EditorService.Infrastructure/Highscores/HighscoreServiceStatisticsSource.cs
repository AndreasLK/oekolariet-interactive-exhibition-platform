using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Highscores;
using EditorService.Facade.DTOs.Statistics;
using EditorService.Facade.Queries.Games;
using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Exceptions;
using HighscoreService.Sdk.Models.Statistics.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;

namespace EditorService.Infrastructure.Highscores
{
        /// <summary>
        /// Gets how the visitors played a game, from HighscoreService' single-game analytics through its SDK.
        /// </summary>
        public sealed class HighscoreServiceStatisticsSource : IGameStatisticsSource
        {
                private readonly IHighscoreServiceClient _highscoreService;

                /// <summary>
                /// Initializes a new instance of the <see cref="HighscoreServiceStatisticsSource"/> class.
                /// </summary>
                /// <param name="highscoreService">The client from HighscoreService's SDK.</param>
                public HighscoreServiceStatisticsSource(IHighscoreServiceClient highscoreService)
                {
                        this._highscoreService = highscoreService;
                }

                /// <inheritdoc/>
                public async Task<PlayStatisticsDto> GetForGameAsync(GetGameStatisticsQuery query, int maxScore, CancellationToken cancellationToken)
                {
                        // 1. Ask for one game with the page's filters, and the max score from the editor's own rules.
                        //    HighscoreService uses the max score to count who reached it and to split the scores into 10 intervals.
                        GameAnalyticsQueryRequest request = new(
                                From: query.FromUtc,
                                To: query.ToUtc,
                                MinAge: query.MinAge,
                                MaxAge: query.MaxAge,
                                MaxScore: maxScore);

                        // 2. Call HighscoreService. Every kind of failure becomes the same 503 for the user.
                        GameAnalyticsResponse response;
                        try
                        {
                                response = await this._highscoreService.GetGameAnalyticsAsync(
                                        gameId: query.GameId, query: request, cancellationToken: cancellationToken);
                        }
                        catch (HighscoreServiceApiException exception)
                        {
                                // HighscoreService answered, but with an error (e.g. 401 or 500).
                                throw new HighscoresUnavailableException(innerException: exception);
                        }
                        catch (HttpRequestException exception)
                        {
                                // HighscoreService did not answer at all (down, wrong address).
                                throw new HighscoresUnavailableException(innerException: exception);
                        }
                        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
                        {
                                // HighscoreService did not answer in time (HttpClient timeout).
                                throw new HighscoresUnavailableException(innerException: exception);
                        }

                        // 3. The score distribution: one bar per interval.
                        List<ScoreIntervalDto> scoreDistribution = [];
                        foreach (ScoreIntervalBucketResponse bucket in response.ScoreDistribution)
                        {
                                scoreDistribution.Add(item: new ScoreIntervalDto
                                {
                                        LowerBound = bucket.LowerBound,
                                        UpperBound = bucket.UpperBound,
                                        PlayCount = bucket.PlayCount
                                });
                        }

                        // 4. How each item was sorted. The names are put on by the handler, which knows the game.
                        List<ItemStatisticsDto> items = [];
                        foreach (ItemThrowStatisticsResponse item in response.ItemStatistics)
                        {
                                items.Add(item: new ItemStatisticsDto
                                {
                                        ItemId = item.ItemId,
                                        CorrectTotal = item.CorrectTotal,
                                        WrongTotal = item.WrongTotal,
                                        WrongPercent = item.WrongPercent
                                });
                        }

                        // 5. The numbers for each age group.
                        List<AgeGroupStatisticsDto> ageGroups = [];
                        foreach (AgeGroupAnalyticsResponse group in response.AgeGroups)
                        {
                                ageGroups.Add(item: new AgeGroupStatisticsDto
                                {
                                        Label = group.BracketLabel,
                                        MinAge = group.MinAge,
                                        MaxAge = group.MaxAge,
                                        TotalPlays = group.PlayCount,
                                        AverageScore = group.AverageScore,
                                        Top10Percent = group.Top10Percent,
                                        FirstPlacePercent = group.FirstPlacePercent,
                                        MaxScorePercent = group.MaxScorePercent
                                });
                        }

                        // 6. Put it together in the editor's own format.
                        return new PlayStatisticsDto
                        {
                                TotalPlays = response.TotalPlays,
                                AverageScore = response.AverageScore,
                                MaxScoreCount = response.MaxScoreCount,
                                MaxScorePercent = response.MaxScorePercent,
                                Top10Count = response.Top10Count,
                                Top10Percent = response.Top10Percent,
                                FirstPlaceCount = response.FirstPlaceCount,
                                FirstPlacePercent = response.FirstPlacePercent,
                                ScoreDistribution = scoreDistribution,
                                Items = items,
                                AgeGroups = ageGroups
                        };
                }
        }
}

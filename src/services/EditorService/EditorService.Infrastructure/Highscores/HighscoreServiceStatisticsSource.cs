using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Highscores;
using EditorService.Facade.DTOs.Statistics;
using EditorService.Facade.Queries.Games;
using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Exceptions;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;

namespace EditorService.Infrastructure.Highscores
{
        /// <summary>
        /// Gets how the visitors played a game, from HighscoreService through its SDK.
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
                public async Task<PlayStatisticsDto> GetForGameAsync(GetGameStatisticsQuery query, CancellationToken cancellationToken)
                {
                        // 1. Ask for one game with the page's filters.
                        //    Plays without a name count, because they are real plays.
                        //    Abandoned plays do not count, because their low scores would make the game look harder than it is.
                        HighscoreQueryRequest request = new(
                                GameId: query.GameId,
                                FromUtc: query.FromUtc,
                                ToUtc: query.ToUtc,
                                MinAge: query.MinAge,
                                MaxAge: query.MaxAge,
                                IncludeUnnamed: true,
                                IncludeTimedOut: false);

                        // 2. Call HighscoreService. Every kind of failure becomes the same 503 for the user.
                        HighscoreStatisticsResponse response;
                        try
                        {
                                response = await this._highscoreService.GetStatisticsAsync(query: request, cancellationToken: cancellationToken);
                        }
                        catch (HighscoreServiceApiException exception)
                        {
                                // HighscoreService answered, but with an error (e.g. 401 until login exists, or 500).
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

                        // 3. Turn each age bracket into the editor's own format.
                        List<AgeGroupStatisticsDto> ageGroups = [];
                        foreach (AgeBracketStatisticsResponse bracket in response.AgeBrackets)
                        {
                                ageGroups.Add(item: new AgeGroupStatisticsDto
                                {
                                        Label = bracket.BracketLabel,
                                        MinAge = bracket.MinAge,
                                        MaxAge = bracket.MaxAge,
                                        TotalPlays = bracket.TotalPlays,
                                        AverageScore = bracket.AverageScore
                                });
                        }

                        // 4. The answer is already limited to this one game, so the top-level numbers are the game's numbers.
                        return new PlayStatisticsDto
                        {
                                TotalPlays = response.TotalPlays,
                                AverageScore = response.AverageScore,
                                MedianScore = response.MedianScore,
                                BestScore = response.MaxScore,
                                Top1RatePercent = response.RankDistribution.Top1RatePercent,
                                Top10RatePercent = response.RankDistribution.Top10RatePercent,
                                AgeGroups = ageGroups
                        };
                }
        }
}

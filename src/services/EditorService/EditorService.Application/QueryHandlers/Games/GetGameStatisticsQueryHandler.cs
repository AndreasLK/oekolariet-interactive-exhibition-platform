using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Highscores;
using EditorService.Application.Interfaces.QueryHandlers.Games;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Enums;
using EditorService.Facade.DTOs.Statistics;
using EditorService.Facade.Queries.Games;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.QueryHandlers.Games
{
        /// <summary>
        /// Gets everything the statistics page shows for one game.
        /// No lock is needed, because nothing is changed.
        /// </summary>
        public sealed class GetGameStatisticsQueryHandler : IGetGameStatisticsQueryHandler
        {
                private readonly IGameRepository _gameRepository;
                private readonly IGameStatisticsSource _statisticsSource;

                /// <summary>
                /// Initializes a new instance of the <see cref="GetGameStatisticsQueryHandler"/> class.
                /// </summary>
                /// <param name="gameRepository">Gets the game.</param>
                /// <param name="statisticsSource">Gets the play numbers from HighscoreService.</param>
                public GetGameStatisticsQueryHandler(IGameRepository gameRepository, IGameStatisticsSource statisticsSource)
                {
                        this._gameRepository = gameRepository;
                        this._statisticsSource = statisticsSource;
                }

                /// <inheritdoc/>
                public async Task<GameStatisticsDto> HandleAsync(GetGameStatisticsQuery query, CancellationToken cancellationToken)
                {
                        // 1. Get the game, or stop with 404 if it does not exist.
                        //    Done first, so HighscoreService is not called for a game that does not exist.
                        SortingGameEntity game = await this._gameRepository.GetSortingGameByIdAsync(id: query.GameId, cancellationToken: cancellationToken)
                                ?? throw new GameNotFoundException(gameId: query.GameId);

                        // 2. The max score comes from the editor's own rules. HighscoreService needs it to count who reached it.
                        int maxScore = game.CalculateMaxScore();

                        // 3. Get the play numbers from HighscoreService. Throws (503) if it is down.
                        PlayStatisticsDto plays = await this._statisticsSource.GetForGameAsync(query: query, maxScore: maxScore, cancellationToken: cancellationToken);

                        // 4. HighscoreService only knows the item ids. Put the names on, so the page can say "Bananskræl".
                        //    An item that has been removed from the game since gets no name (null).
                        List<ItemStatisticsDto> namedItems = [];
                        foreach (ItemStatisticsDto item in plays.Items)
                        {
                                CategoryItemEntity? categoryItem = game.CategoryItems.FirstOrDefault(predicate: candidate => candidate.Id == item.ItemId);
                                namedItems.Add(item: item with { Name = categoryItem?.Name });
                        }

                        // 5. Hardest items first, so the page can just show the list.
                        List<ItemStatisticsDto> hardestFirst = namedItems.OrderByDescending(keySelector: item => item.WrongPercent).ToList();

                        // 6. Ask the domain how hard the game is.
                        //    It follows the filters, so e.g. "10-12 år" can find the game too hard while adults find it fitting.
                        Difficulty difficulty = game.RateDifficulty(
                                averageScore: plays.AverageScore,
                                maxScorePercent: plays.MaxScorePercent,
                                playCount: plays.TotalPlays);

                        // 7. Put it all together for the page.
                        return new GameStatisticsDto
                        {
                                GameId = game.Id,
                                Title = game.Title,
                                Status = game.Status.ToString(),
                                MaxScore = maxScore,
                                Difficulty = difficulty.ToString(),
                                Plays = plays with { Items = hardestFirst }
                        };
                }
        }
}

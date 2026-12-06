using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Highscores;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Application.QueryHandlers.Games;
using EditorService.Application.Tests.TestData;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Facade.DTOs.Statistics;
using EditorService.Facade.Queries.Games;
using Moq;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace EditorService.Application.Tests.QueryHandlers.Games
{
        /// <summary>
        /// Tests that GetGameStatisticsQueryHandler puts the game and the play numbers together.
        /// The difficulty rule itself is tested in the domain tests.
        /// </summary>
        public class GetGameStatisticsQueryHandlerTests
        {
                private readonly Mock<IGameRepository> _repository = new();
                private readonly Mock<IGameStatisticsSource> _statisticsSource = new();
                private readonly GetGameStatisticsQueryHandler _handler;

                /// <summary>
                /// Runs before each test. xUnit makes a new instance per test, so every test gets fresh mocks.
                /// </summary>
                public GetGameStatisticsQueryHandlerTests()
                {
                        this._handler = new GetGameStatisticsQueryHandler(
                                gameRepository: this._repository.Object,
                                statisticsSource: this._statisticsSource.Object);
                }

                // ---------- Helpers ----------

                /// <summary>Makes play numbers with the given average and items. The rest does not matter here.</summary>
                /// <param name="averageScore">The visitors' average score.</param>
                /// <param name="totalPlays">How many times the game was played.</param>
                /// <param name="items">How each item was sorted. Empty if not given.</param>
                /// <returns>Play numbers as HighscoreService would give them, without item names.</returns>
                private static PlayStatisticsDto CreatePlays(double averageScore, int totalPlays, IReadOnlyList<ItemStatisticsDto>? items = null)
                {
                        return new PlayStatisticsDto
                        {
                                TotalPlays = totalPlays,
                                AverageScore = averageScore,
                                MaxScoreCount = 0,
                                MaxScorePercent = 0,
                                Top10Count = 8,
                                Top10Percent = 40,
                                FirstPlaceCount = 1,
                                FirstPlacePercent = 5,
                                ScoreDistribution = [],
                                Items = items ?? [],
                                AgeGroups = []
                        };
                }

                /// <summary>A question for one game with no filters: all time, all ages.</summary>
                /// <param name="gameId">The game to ask about.</param>
                /// <returns>A query without filters.</returns>
                private static GetGameStatisticsQuery CreateQueryWithoutFilters(Guid gameId)
                {
                        return new GetGameStatisticsQuery(GameId: gameId, FromUtc: null, ToUtc: null, MinAge: null, MaxAge: null);
                }

                /// <summary>Makes the fake database find the game.</summary>
                /// <param name="game">The game it should find.</param>
                private void GivenTheGameExists(SortingGameEntity game)
                {
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: game);
                }

                /// <summary>Makes the fake database answer "not found", like the real one does for an unknown id.</summary>
                /// <param name="gameId">The id it should not find.</param>
                private void GivenTheGameDoesNotExist(Guid gameId)
                {
                        SortingGameEntity? noGame = null;
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(gameId, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: noGame);
                }

                // ---------- Tests ----------

                /// <summary>
                /// The answer has the game's own data, the play numbers as they came, and the difficulty.
                /// Max score is 50, so an average of 30 (60 %) is fitting.
                /// </summary>
                [Fact]
                public async Task HandleAsyncCombinesTheGameAndThePlayNumbers()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateReadyToPublish().Game;
                        this._repository
                                .Setup(expression: repository => repository.GetSortingGameByIdAsync(game.Id, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: game);

                        GetGameStatisticsQuery query = new(GameId: game.Id, FromUtc: GameFactory.NOW.AddDays(-7), ToUtc: GameFactory.NOW, MinAge: 10, MaxAge: 12);
                        PlayStatisticsDto plays = CreatePlays(averageScore: 30, totalPlays: 20);
                        this._statisticsSource
                                .Setup(expression: source => source.GetForGameAsync(query, 50, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: plays);

                        // Act
                        GameStatisticsDto result = await this._handler.HandleAsync(query: query, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        Assert.Equal(expected: game.Id, actual: result.GameId);
                        Assert.Equal(expected: "Affaldsspil", actual: result.Title);
                        Assert.Equal(expected: "Draft", actual: result.Status);
                        Assert.Equal(expected: 50, actual: result.MaxScore);
                        Assert.Equal(expected: "Fitting", actual: result.Difficulty);
                        Assert.Equal(expected: 20, actual: result.Plays.TotalPlays);
                }

                /// <summary>A game that does not exist gives 404, and HighscoreService is never called.</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenGameDoesNotExist()
                {
                        // Arrange
                        Guid unknownId = Guid.NewGuid();
                        this.GivenTheGameDoesNotExist(gameId: unknownId);
                        GetGameStatisticsQuery query = CreateQueryWithoutFilters(gameId: unknownId);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(query: query, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert: 404 ...
                        await Assert.ThrowsAsync<GameNotFoundException>(testCode: act);

                        // ... and the handler stopped before it asked HighscoreService for anything.
                        Assert.Empty(collection: this._statisticsSource.Invocations);
                }

                /// <summary>When HighscoreService is down, the error goes on, so the page shows 503.</summary>
                [Fact]
                public async Task HandleAsyncThrowsWhenHighscoresAreUnavailable()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateReadyToPublish().Game;
                        this.GivenTheGameExists(game: game);
                        GetGameStatisticsQuery query = CreateQueryWithoutFilters(gameId: game.Id);

                        HighscoresUnavailableException highscoreServiceIsDown = new(innerException: new HttpRequestException());
                        this._statisticsSource
                                .Setup(expression: source => source.GetForGameAsync(query, 50, It.IsAny<CancellationToken>()))
                                .ThrowsAsync(exception: highscoreServiceIsDown);

                        // Act
                        Func<Task> act = () => this._handler.HandleAsync(query: query, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert
                        await Assert.ThrowsAsync<HighscoresUnavailableException>(testCode: act);
                }
                /// <summary>
                /// The items get their names from the game and come hardest first.
                /// An item that is no longer in the game keeps no name.
                /// </summary>
                [Fact]
                public async Task HandleAsyncNamesTheItemsHardestFirst()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateReadyToPublish().Game;
                        this.GivenTheGameExists(game: game);
                        GetGameStatisticsQuery query = CreateQueryWithoutFilters(gameId: game.Id);

                        Guid bananaPeelId = game.CategoryItems[0].Id;
                        Guid removedItemId = Guid.NewGuid();
                        List<ItemStatisticsDto> items =
                        [
                                new ItemStatisticsDto { ItemId = bananaPeelId, CorrectTotal = 9, WrongTotal = 1, WrongPercent = 10 },
                                new ItemStatisticsDto { ItemId = removedItemId, CorrectTotal = 5, WrongTotal = 5, WrongPercent = 50 }
                        ];
                        this._statisticsSource
                                .Setup(expression: source => source.GetForGameAsync(query, 50, It.IsAny<CancellationToken>()))
                                .ReturnsAsync(value: CreatePlays(averageScore: 30, totalPlays: 20, items: items));

                        // Act
                        GameStatisticsDto result = await this._handler.HandleAsync(query: query, cancellationToken: TestContext.Current.CancellationToken);

                        // Assert: the removed item is wrong half the time, so it comes first, without a name ...
                        Assert.Equal(expected: removedItemId, actual: result.Plays.Items[0].ItemId);
                        Assert.Null(result.Plays.Items[0].Name);

                        // ... and the banana peel comes second, with its name from the game.
                        Assert.Equal(expected: bananaPeelId, actual: result.Plays.Items[1].ItemId);
                        Assert.Equal(expected: "Bananskræl", actual: result.Plays.Items[1].Name);
                }
        }
}

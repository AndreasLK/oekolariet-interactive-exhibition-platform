using HighscoreService.Application.Models;
using HighscoreService.Application.UseCases;
using HighscoreService.Domain.Entities;

namespace HighscoreService.Tests.Application
{
        /// <summary>
        /// Verifies 10-interval score histograms, per-item accuracy percentages, age-group breakdowns,
        /// negative/overflow score tracking, and empty-set safety in <see cref="GameAnalyticsCalculator"/>.
        /// </summary>
        public sealed class GameAnalyticsCalculatorTests
        {
                /// <summary>
                /// Ensures empty play sets produce zeroed metrics without <c>NaN</c> or exceptions.
                /// </summary>
                [Fact]
                public void BuildReport_WhenNoPlaysExist_ReturnsZeroedBucketsAndEmptyItems()
                {
                        GameAnalyticsQuery query = new(
                                GameId: Guid.CreateVersion7(),
                                FromUtc: null,
                                ToUtc: null,
                                MinAge: null,
                                MaxAge: null,
                                MaxScore: 100);

                        GameAnalyticsReport report = GameAnalyticsCalculator.BuildReport(query: query, plays: []);

                        Assert.Equal(expected: 0, actual: report.TotalPlays);
                        Assert.Equal(expected: 0.0, actual: report.AverageScore);
                        Assert.Equal(expected: 0.0, actual: report.Top10Percent);
                        Assert.Equal(expected: 10, actual: report.ScoreDistribution.Count);
                        Assert.All(collection: report.ScoreDistribution, action: bucket => Assert.Equal(expected: 0, actual: bucket.PlayCount));
                        Assert.Empty(collection: report.ItemStatistics);
                        Assert.Equal(expected: 7, actual: report.AgeGroups.Count);
                }

                /// <summary>
                /// Verifies 10-interval bucketing (including maxScore, negative, and overflow scores),
                /// per-item wrong throw rates, and age-group metrics.
                /// </summary>
                [Fact]
                public void BuildReport_AggregatesBucketsItemsAgeGroupsAndNegativeScoresAccurately()
                {
                        Guid item1 = Guid.Parse(input: "00000000-0000-0000-0000-000000000001");
                        Guid item2 = Guid.Parse(input: "00000000-0000-0000-0000-000000000002");

                        List<GamePlayAnalyticsProjection> plays =
                        [
                                new(Score: 100, Age: 9, RankingAtTimeOfScoring: 1, ItemThrows:
                                [
                                        HighscoreItemThrow.Create(itemId: item1, correct: 3, wrong: 1),
                                        HighscoreItemThrow.Create(itemId: item2, correct: 0, wrong: 0)
                                ]),
                                new(Score: 55, Age: 10, RankingAtTimeOfScoring: 4, ItemThrows:
                                [
                                        HighscoreItemThrow.Create(itemId: item1, correct: 1, wrong: 3)
                                ]),
                                new(Score: -20, Age: 25, RankingAtTimeOfScoring: 12, ItemThrows: []),
                                new(Score: 120, Age: null, RankingAtTimeOfScoring: 2, ItemThrows: [])
                        ];

                        GameAnalyticsQuery query = new(
                                GameId: Guid.CreateVersion7(),
                                FromUtc: null,
                                ToUtc: null,
                                MinAge: null,
                                MaxAge: null,
                                MaxScore: 100);

                        GameAnalyticsReport report = GameAnalyticsCalculator.BuildReport(query: query, plays: plays);

                        Assert.Equal(expected: 4, actual: report.TotalPlays);
                        Assert.Equal(expected: 3, actual: report.Top10Count);
                        Assert.Equal(expected: 75.0, actual: report.Top10Percent);
                        Assert.Equal(expected: 1, actual: report.FirstPlaceCount);
                        Assert.Equal(expected: 25.0, actual: report.FirstPlacePercent);
                        Assert.Equal(expected: 1, actual: report.MaxScoreCount);
                        Assert.Equal(expected: 25.0, actual: report.MaxScorePercent);
                        Assert.Equal(expected: 63.75, actual: report.AverageScore);
                        Assert.Equal(expected: 1, actual: report.BelowZeroCount);
                        Assert.Equal(expected: 1, actual: report.AboveMaxScoreCount);

                        // Score 55 falls in [50, 60) -> index 5; Score 100 falls in [90, 100] -> index 9.
                        Assert.Equal(expected: 1, actual: report.ScoreDistribution[5].PlayCount);
                        Assert.Equal(expected: 1, actual: report.ScoreDistribution[9].PlayCount);

                        // Item1: 4 correct, 4 wrong -> 50%; Item2: 0 correct, 0 wrong -> 0%.
                        ItemThrowStatistics item1Stats = report.ItemStatistics.Single(predicate: s => s.ItemId == item1);
                        Assert.Equal(expected: 4, actual: item1Stats.CorrectTotal);
                        Assert.Equal(expected: 4, actual: item1Stats.WrongTotal);
                        Assert.Equal(expected: 50.0, actual: item1Stats.WrongPercent);

                        ItemThrowStatistics item2Stats = report.ItemStatistics.Single(predicate: s => s.ItemId == item2);
                        Assert.Equal(expected: 0.0, actual: item2Stats.WrongPercent);

                        // Age group "7-12": 2 plays (100 and 55), avg 77.5, 100% top10, 50% first place, 50% maxScore.
                        AgeGroupAnalytics kids = report.AgeGroups.Single(predicate: g => g.BracketLabel == "7-12");
                        Assert.Equal(expected: 2, actual: kids.PlayCount);
                        Assert.Equal(expected: 77.5, actual: kids.AverageScore);
                        Assert.Equal(expected: 100.0, actual: kids.Top10Percent);
                        Assert.Equal(expected: 50.0, actual: kids.FirstPlacePercent);
                        Assert.Equal(expected: 50.0, actual: kids.MaxScorePercent);
                }
        }
}


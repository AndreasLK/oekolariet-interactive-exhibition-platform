using HighscoreService.Application.Models;
using HighscoreService.Domain.Entities;

namespace HighscoreService.Application.UseCases
{
        /// <summary>
        /// Pure calculation routines for building strictly numeric single-game analytics reports.
        /// </summary>
        /// <remarks>
        /// Trade-off: Keeps <c>ScoreDistribution</c> strictly to 10 equal intervals across <c>[0..MaxScore]</c>
        /// and surfaces negative or overflow scores in separate <c>BelowZeroCount</c>/<c>AboveMaxScoreCount</c>
        /// counters so negative penalties never skew or crash interval bucketing.
        /// </remarks>
        public static class GameAnalyticsCalculator
        {
                private const double PERCENT_MULTIPLIER = 100.0;
                private const int SCORE_INTERVAL_COUNT = 10;
                private const int TOP_1_RANK = 1;
                private const int TOP_10_RANK = 10;
                private const int ROUND_DECIMALS = 2;

                private static readonly (string Label, int? MinAge, int? MaxAge)[] AGE_BRACKETS =
                [
                        ("0-6", 0, 6),
                        ("7-12", 7, 12),
                        ("13-17", 13, 17),
                        ("18-30", 18, 30),
                        ("31-50", 31, 50),
                        ("51+", 51, 200),
                        ("Unknown", null, null)
                ];

                /// <summary>
                /// Computes a numeric <see cref="GameAnalyticsReport"/> from filtered play projections.
                /// </summary>
                /// <param name="query">Validated query parameters.</param>
                /// <param name="plays">Filtered PII-free play projections.</param>
                /// <returns>The aggregated analytics report.</returns>
                public static GameAnalyticsReport BuildReport(
                        GameAnalyticsQuery query,
                        IReadOnlyList<GamePlayAnalyticsProjection> plays)
                {
                        int totalPlays = plays.Count;
                        int top10Count = plays.Count(predicate: play => IsTop10(rank: play.RankingAtTimeOfScoring));
                        int firstPlaceCount = plays.Count(predicate: play => IsFirstPlace(rank: play.RankingAtTimeOfScoring));
                        int maxScoreCount = plays.Count(predicate: play => play.Score == query.MaxScore);
                        double averageScore = totalPlays == 0
                                ? 0.0
                                : Math.Round(value: plays.Average(selector: play => play.Score), digits: ROUND_DECIMALS);

                        (IReadOnlyList<ScoreIntervalBucket> distribution, int belowZeroCount, int aboveMaxScoreCount) =
                                BuildScoreDistribution(plays: plays, maxScore: query.MaxScore);

                        return new GameAnalyticsReport(
                                GameId: query.GameId,
                                FromUtc: query.FromUtc,
                                ToUtc: query.ToUtc,
                                MinAge: query.MinAge,
                                MaxAge: query.MaxAge,
                                MaxScore: query.MaxScore,
                                TotalPlays: totalPlays,
                                Top10Count: top10Count,
                                Top10Percent: CalculatePercent(part: top10Count, total: totalPlays),
                                FirstPlaceCount: firstPlaceCount,
                                FirstPlacePercent: CalculatePercent(part: firstPlaceCount, total: totalPlays),
                                MaxScoreCount: maxScoreCount,
                                MaxScorePercent: CalculatePercent(part: maxScoreCount, total: totalPlays),
                                AverageScore: averageScore,
                                BelowZeroCount: belowZeroCount,
                                AboveMaxScoreCount: aboveMaxScoreCount,
                                ScoreDistribution: distribution,
                                ItemStatistics: BuildItemStatistics(plays: plays),
                                AgeGroups: BuildAgeGroups(plays: plays, maxScore: query.MaxScore));
                }

                private static (IReadOnlyList<ScoreIntervalBucket> Buckets, int BelowZeroCount, int AboveMaxScoreCount)
                        BuildScoreDistribution(IReadOnlyList<GamePlayAnalyticsProjection> plays, int maxScore)
                {
                        int[] counts = new int[SCORE_INTERVAL_COUNT];
                        int belowZeroCount = 0;
                        int aboveMaxScoreCount = 0;
                        double intervalWidth = maxScore / (double)SCORE_INTERVAL_COUNT;

                        foreach (GamePlayAnalyticsProjection play in plays)
                        {
                                if (play.Score < 0)
                                {
                                        belowZeroCount++;
                                        continue;
                                }

                                if (play.Score > maxScore)
                                {
                                        aboveMaxScoreCount++;
                                        continue;
                                }

                                // Ensure scores equal to MaxScore always fall inside the final closed bucket [9*w, maxScore].
                                int bucketIndex = play.Score == maxScore
                                        ? SCORE_INTERVAL_COUNT - 1
                                        : Math.Min(val1: SCORE_INTERVAL_COUNT - 1, val2: (int)Math.Floor(d: play.Score / intervalWidth));
                                counts[bucketIndex]++;
                        }

                        ScoreIntervalBucket[] buckets = new ScoreIntervalBucket[SCORE_INTERVAL_COUNT];
                        for (int index = 0; index < SCORE_INTERVAL_COUNT; index++)
                        {
                                double lower = Math.Round(value: index * intervalWidth, digits: ROUND_DECIMALS);
                                double upper = index == SCORE_INTERVAL_COUNT - 1
                                        ? maxScore
                                        : Math.Round(value: (index + 1) * intervalWidth, digits: ROUND_DECIMALS);

                                buckets[index] = new ScoreIntervalBucket(
                                        IntervalIndex: index,
                                        LowerBound: lower,
                                        UpperBound: upper,
                                        PlayCount: counts[index]);
                        }

                        return (buckets, belowZeroCount, aboveMaxScoreCount);
                }

                private static IReadOnlyList<ItemThrowStatistics> BuildItemStatistics(
                        IReadOnlyList<GamePlayAnalyticsProjection> plays)
                {
                        Dictionary<Guid, (int Correct, int Wrong)> totalsByItem = [];
                        foreach (GamePlayAnalyticsProjection play in plays)
                        {
                                AccumulateItemThrows(totalsByItem: totalsByItem, itemThrows: play.ItemThrows);
                        }

                        return
                        [
                                .. totalsByItem
                                        .OrderBy(keySelector: pair => pair.Key)
                                        .Select(selector: pair =>
                                        {
                                                int totalThrows = pair.Value.Correct + pair.Value.Wrong;
                                                return new ItemThrowStatistics(
                                                        ItemId: pair.Key,
                                                        CorrectTotal: pair.Value.Correct,
                                                        WrongTotal: pair.Value.Wrong,
                                                        WrongPercent: CalculatePercent(part: pair.Value.Wrong, total: totalThrows));
                                        })
                        ];
                }

                private static void AccumulateItemThrows(
                        Dictionary<Guid, (int Correct, int Wrong)> totalsByItem,
                        IReadOnlyList<HighscoreItemThrow>? itemThrows)
                {
                        if (itemThrows is null || itemThrows.Count == 0)
                        {
                                return;
                        }

                        foreach (HighscoreItemThrow entry in itemThrows)
                        {
                                totalsByItem.TryGetValue(key: entry.ItemId, value: out (int Correct, int Wrong) existing);
                                totalsByItem[entry.ItemId] = (
                                        existing.Correct + entry.Correct,
                                        existing.Wrong + entry.Wrong);
                        }
                }

                private static IReadOnlyList<AgeGroupAnalytics> BuildAgeGroups(
                        IReadOnlyList<GamePlayAnalyticsProjection> plays,
                        int maxScore)
                {
                        AgeGroupAnalytics[] results = new AgeGroupAnalytics[AGE_BRACKETS.Length];
                        for (int index = 0; index < AGE_BRACKETS.Length; index++)
                        {
                                (string label, int? minAge, int? maxAge) = AGE_BRACKETS[index];
                                results[index] = BuildSingleAgeGroup(
                                        label: label,
                                        minAge: minAge,
                                        maxAge: maxAge,
                                        plays: plays,
                                        maxScore: maxScore);
                        }

                        return results;
                }

                private static AgeGroupAnalytics BuildSingleAgeGroup(
                        string label,
                        int? minAge,
                        int? maxAge,
                        IReadOnlyList<GamePlayAnalyticsProjection> plays,
                        int maxScore)
                {
                        List<GamePlayAnalyticsProjection> matching =
                        [
                                .. plays.Where(predicate: play => MatchesAgeBracket(age: play.Age, minAge: minAge, maxAge: maxAge))
                        ];

                        int count = matching.Count;
                        if (count == 0)
                        {
                                return new AgeGroupAnalytics(
                                        BracketLabel: label,
                                        MinAge: minAge,
                                        MaxAge: maxAge,
                                        PlayCount: 0,
                                        AverageScore: 0.0,
                                        Top10Percent: 0.0,
                                        FirstPlacePercent: 0.0,
                                        MaxScorePercent: 0.0);
                        }

                        int top10Count = matching.Count(predicate: play => IsTop10(rank: play.RankingAtTimeOfScoring));
                        int firstPlaceCount = matching.Count(predicate: play => IsFirstPlace(rank: play.RankingAtTimeOfScoring));
                        int maxScoreCount = matching.Count(predicate: play => play.Score == maxScore);

                        return new AgeGroupAnalytics(
                                BracketLabel: label,
                                MinAge: minAge,
                                MaxAge: maxAge,
                                PlayCount: count,
                                AverageScore: Math.Round(value: matching.Average(selector: play => play.Score), digits: ROUND_DECIMALS),
                                Top10Percent: CalculatePercent(part: top10Count, total: count),
                                FirstPlacePercent: CalculatePercent(part: firstPlaceCount, total: count),
                                MaxScorePercent: CalculatePercent(part: maxScoreCount, total: count));
                }

                private static bool MatchesAgeBracket(int? age, int? minAge, int? maxAge)
                {
                        if (!minAge.HasValue && !maxAge.HasValue)
                        {
                                return !age.HasValue;
                        }

                        return age.HasValue && age.Value >= minAge!.Value && age.Value <= maxAge!.Value;
                }

                private static bool IsTop10(int? rank) => rank.HasValue && rank.Value <= TOP_10_RANK;

                private static bool IsFirstPlace(int? rank) => rank.HasValue && rank.Value == TOP_1_RANK;

                private static double CalculatePercent(int part, int total)
                {
                        return total == 0
                                ? 0.0
                                : Math.Round(value: (part * PERCENT_MULTIPLIER) / total, digits: ROUND_DECIMALS);
                }
        }
}


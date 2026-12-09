namespace ScreenServer.Tests.Common;

using HighscoreService.Sdk.Models.Statistics.Responses;
using ScreenServer.Application.Common;

/// <summary>
/// Unit tests for <see cref="BestAgeGroupSelector"/>.
/// </summary>
public sealed class BestAgeGroupSelectorTests
{
        private const int MIN_AGE_CHILD = 7;
        private const int MAX_AGE_CHILD = 9;
        private const int MIN_AGE_TWEEN = 10;
        private const int MAX_AGE_TWEEN = 12;
        private const int PLAY_COUNT_LOW = 5;
        private const int PLAY_COUNT_HIGH = 12;
        private const double AVERAGE_SCORE_LOW = 40.0;
        private const double AVERAGE_SCORE_HIGH = 85.5;
        private const double AVERAGE_SCORE_UNKNOWN = 99.0;

        /// <summary>
        /// Verifies that the known age bracket with the highest average score wins and the Unknown bracket is ignored.
        /// </summary>
        [Fact]
        public void SelectBestBracketLabel_ExcludesUnknownAndPicksHighestAverage()
        {
                List<AgeGroupAnalyticsResponse> groups =
                [
                        new AgeGroupAnalyticsResponse(
                                BracketLabel: "Unknown",
                                MinAge: null,
                                MaxAge: null,
                                PlayCount: PLAY_COUNT_HIGH,
                                AverageScore: AVERAGE_SCORE_UNKNOWN,
                                Top10Percent: 0,
                                FirstPlacePercent: 0,
                                MaxScorePercent: 0),
                        new AgeGroupAnalyticsResponse(
                                BracketLabel: "7-9",
                                MinAge: MIN_AGE_CHILD,
                                MaxAge: MAX_AGE_CHILD,
                                PlayCount: PLAY_COUNT_HIGH,
                                AverageScore: AVERAGE_SCORE_LOW,
                                Top10Percent: 0,
                                FirstPlacePercent: 0,
                                MaxScorePercent: 0),
                        new AgeGroupAnalyticsResponse(
                                BracketLabel: "10-12",
                                MinAge: MIN_AGE_TWEEN,
                                MaxAge: MAX_AGE_TWEEN,
                                PlayCount: PLAY_COUNT_LOW,
                                AverageScore: AVERAGE_SCORE_HIGH,
                                Top10Percent: 0,
                                FirstPlacePercent: 0,
                                MaxScorePercent: 0)
                ];

                string best = BestAgeGroupSelector.SelectBestBracketLabel(ageGroups: groups);

                Assert.Equal(expected: "10-12", actual: best);
        }

        /// <summary>
        /// Verifies that equal average scores break ties deterministically by higher play count.
        /// </summary>
        [Fact]
        public void SelectBestBracketLabel_BreaksTieByPlayCount()
        {
                List<AgeGroupAnalyticsResponse> groups =
                [
                        new AgeGroupAnalyticsResponse(
                                BracketLabel: "7-9",
                                MinAge: MIN_AGE_CHILD,
                                MaxAge: MAX_AGE_CHILD,
                                PlayCount: PLAY_COUNT_LOW,
                                AverageScore: AVERAGE_SCORE_HIGH,
                                Top10Percent: 0,
                                FirstPlacePercent: 0,
                                MaxScorePercent: 0),
                        new AgeGroupAnalyticsResponse(
                                BracketLabel: "10-12",
                                MinAge: MIN_AGE_TWEEN,
                                MaxAge: MAX_AGE_TWEEN,
                                PlayCount: PLAY_COUNT_HIGH,
                                AverageScore: AVERAGE_SCORE_HIGH,
                                Top10Percent: 0,
                                FirstPlacePercent: 0,
                                MaxScorePercent: 0)
                ];

                string best = BestAgeGroupSelector.SelectBestBracketLabel(ageGroups: groups);

                Assert.Equal(expected: "10-12", actual: best);
        }

        /// <summary>
        /// Verifies that empty or zero-play inputs return an empty string.
        /// </summary>
        [Fact]
        public void SelectBestBracketLabel_ReturnsEmptyWhenNoPlayedKnownBracketsExist()
        {
                List<AgeGroupAnalyticsResponse> groups =
                [
                        new AgeGroupAnalyticsResponse(
                                BracketLabel: "10-12",
                                MinAge: MIN_AGE_TWEEN,
                                MaxAge: MAX_AGE_TWEEN,
                                PlayCount: 0,
                                AverageScore: AVERAGE_SCORE_HIGH,
                                Top10Percent: 0,
                                FirstPlacePercent: 0,
                                MaxScorePercent: 0)
                ];

                Assert.Equal(expected: string.Empty, actual: BestAgeGroupSelector.SelectBestBracketLabel(ageGroups: groups));
                Assert.Equal(expected: string.Empty, actual: BestAgeGroupSelector.SelectBestBracketLabel(ageGroups: null));
        }
}


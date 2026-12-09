namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Represents a single interval bucket in the 10-bucket score distribution from 0 to MaxScore.
        /// </summary>
        /// <param name="IntervalIndex">Zero-based bucket index (0 through 9).</param>
        /// <param name="LowerBound">Inclusive lower score bound of the interval.</param>
        /// <param name="UpperBound">Upper score bound of the interval (inclusive on the final bucket, exclusive otherwise).</param>
        /// <param name="PlayCount">Number of plays falling inside this interval.</param>
        public sealed record ScoreIntervalBucket(
                int IntervalIndex,
                double LowerBound,
                double UpperBound,
                int PlayCount);
}


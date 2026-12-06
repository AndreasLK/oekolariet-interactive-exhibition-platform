namespace HighscoreService.Sdk.Models.Statistics.Responses
{
        /// <summary>
        /// Represents one interval bucket in the 10-bucket score distribution from 0 to MaxScore.
        /// </summary>
        public sealed record ScoreIntervalBucketResponse(
                int IntervalIndex,
                double LowerBound,
                double UpperBound,
                int PlayCount);
}


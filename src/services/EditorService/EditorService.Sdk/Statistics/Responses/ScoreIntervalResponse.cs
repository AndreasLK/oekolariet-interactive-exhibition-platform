using System;

namespace EditorService.Sdk.Statistics.Responses
{
        /// <summary>
        /// One bar in the score distribution.
        /// </summary>
        /// <param name="LowerBound">The lowest score in the interval.</param>
        /// <param name="UpperBound">The highest score in the interval.</param>
        /// <param name="PlayCount">How many plays ended in this interval.</param>
        public sealed record ScoreIntervalResponse(double LowerBound, double UpperBound, int PlayCount);
}

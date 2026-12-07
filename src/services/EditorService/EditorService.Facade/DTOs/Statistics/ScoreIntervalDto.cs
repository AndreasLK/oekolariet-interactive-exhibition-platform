using System;

namespace EditorService.Facade.DTOs.Statistics
{
        /// <summary>
        /// One bar in the score distribution: how many plays ended with a score in this interval.
        /// </summary>
        public sealed record ScoreIntervalDto
        {
                /// <summary>Gets the lowest score in the interval.</summary>
                public required double LowerBound { get; init; }

                /// <summary>Gets the highest score in the interval.</summary>
                public required double UpperBound { get; init; }

                /// <summary>Gets how many plays ended in this interval.</summary>
                public required int PlayCount { get; init; }
        }
}

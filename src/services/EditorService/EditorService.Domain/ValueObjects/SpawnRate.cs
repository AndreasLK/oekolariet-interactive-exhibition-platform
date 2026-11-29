using EditorService.Domain.Exceptions;
using static EditorService.Domain.Common.DomainConstants;

namespace EditorService.Domain.ValueObjects
{
        /// <summary>
        /// How often an item appears in the game, e.g. 3 times every 10 seconds.
        /// The count and the interval only make sense together, so they are one value object.
        /// </summary>
        public sealed record SpawnRate
        {
                /// <summary>Gets how many times the item appears in each interval.</summary>
                public int Count { get; private init; }

                /// <summary>Gets the length of the interval in seconds.</summary>
                public int IntervalSeconds { get; private init; }

                /// <summary>
                /// Initializes a new instance of the <see cref="SpawnRate"/> class for EF Core.
                /// </summary>
                private SpawnRate()
                {
                }

                /// <summary>
                /// Creates a new spawn rate after checking both values.
                /// </summary>
                /// <param name="count">How many times the item appears in each interval.</param>
                /// <param name="intervalSeconds">The length of the interval in seconds.</param>
                public SpawnRate(int count, int intervalSeconds)
                {
                        // 1. Check the count.
                        bool isAllowedCount = count >= MIN_SPAWN_COUNT && count <= MAX_SPAWN_COUNT;
                        if (!isAllowedCount)
                        {
                                throw new DomainValidationException(message: $"Count must be between {MIN_SPAWN_COUNT} and {MAX_SPAWN_COUNT}.");
                        }

                        // 2. Check the interval.
                        bool isAllowedInterval = intervalSeconds >= MIN_SPAWN_INTERVAL_SECONDS && intervalSeconds <= MAX_SPAWN_INTERVAL_SECONDS;
                        if (!isAllowedInterval)
                        {
                                throw new DomainValidationException(message: $"Interval must be between {MIN_SPAWN_INTERVAL_SECONDS} and {MAX_SPAWN_INTERVAL_SECONDS} seconds.");
                        }

                        // 3. Both are valid, so save them.
                        this.Count = count;
                        this.IntervalSeconds = intervalSeconds;
                }

                /// <summary>Gets the default spawn rate: once every 10 seconds.</summary>
                public static SpawnRate Default => new(count: DEFAULT_SPAWN_COUNT, intervalSeconds: DEFAULT_SPAWN_INTERVAL_SECONDS);
        }
}

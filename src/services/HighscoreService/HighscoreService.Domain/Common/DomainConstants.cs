namespace HighscoreService.Domain.Common
{
        /// <summary>
        /// Defines domain-wide validation bounds and defaults for the Highscore Service.
        /// </summary>
        public static class DomainConstants
        {
                /// <summary>
                /// Minimum allowed player age in years.
                /// </summary>
                public const int MIN_PLAYER_AGE = 0;

                /// <summary>
                /// Maximum allowed player age in years.
                /// </summary>
                public const int MAX_PLAYER_AGE = 150;

                /// <summary>
                /// Maximum allowed character length for a player's display name.
                /// </summary>
                public const int MAX_PLAYER_NAME_LENGTH = 50;

                /// <summary>
                /// Minimum allowed score value (negative scores are permitted for wrong-throw penalties).
                /// </summary>
                public const int MIN_SCORE = -100_000;

                /// <summary>
                /// Maximum allowed score value to guard against arithmetic overflow in aggregations.
                /// </summary>
                public const int MAX_SCORE = 10_000_000;

                /// <summary>
                /// Maximum number of distinct item throw entries accepted for a single play.
                /// </summary>
                public const int MAX_ITEM_THROWS_PER_PLAY = 2_000;

                /// <summary>
                /// Normalized string length of a colon-separated MAC address (AA:BB:CC:DD:EE:FF).
                /// </summary>
                public const int MAC_ADDRESS_LENGTH = 17;

                /// <summary>
                /// Minimum valid 1-based leaderboard rank.
                /// </summary>
                public const int MIN_RANK = 1;
        }
}


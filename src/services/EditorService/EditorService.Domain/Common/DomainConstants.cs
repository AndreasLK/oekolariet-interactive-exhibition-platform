using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Domain.Common
{
        public static class DomainConstants
        {
                /// <summary>
                /// Maximum allowed character length for an actor identifier.
                /// </summary>
                public const int MAX_ACTOR_ID_LENGTH = 128;

                /// <summary>
                /// Maximum allowed character length for a game title.
                /// </summary>
                public const int MAX_GAME_TITLE_LENGTH = 150;

                /// <summary>
                /// Maximum allowed character length for the name of the person holding an edit lock.
                /// </summary>
                public const int MAX_LOCK_HOLDER_NAME_LENGTH = 100;

                /// <summary>
                /// Maximum allowed character length for the name of the device holding an edit lock.
                /// </summary>
                public const int MAX_LOCK_DEVICE_NAME_LENGTH = 100;

                /// <summary>
                /// Number of minutes an edit lock stays valid without being renewed.
                /// </summary>
                public const int EDIT_LOCK_DURATION_MINUTES = 15;

                /// <summary>
                /// Maximum allowed character length for a bin name.
                /// </summary>
                public const int MAX_BIN_NAME_LENGTH = 100;

                /// <summary>Maximum allowed character length for a waste item name.</summary>
                public const int MAX_WASTE_ITEM_NAME_LENGTH = 100;

                /// <summary>Maximum allowed character length for an explanation shown to the player.</summary>
                public const int MAX_EXPLANATION_LENGTH = 500;

                /// <summary>Maximum allowed character length for a category receiver name.</summary>
                public const int MAX_CATEGORY_RECEIVER_NAME_LENGTH = 50;

                /// <summary>Maximum allowed character length for a color string, e.g. "#1D9E75".</summary>
                public const int MAX_COLOR_LENGTH = 20;
                /// <summary>
                /// Maximum allowed character length for a category item name.
                /// </summary>
                public const int MAX_CATEGORY_ITEM_NAME_LENGTH = 100;
                /// <summary> Maximum allowed character length for an explanation shown to the player.</summary>

                /// <summary>The smallest allowed percent on the screen, used for positions and areas.</summary>
                /// <remarks>Used by the <c>Position</c> and <c>Area</c> value objects.</remarks>
                public const double MIN_PERCENT = 0;

                /// <summary>The largest allowed percent on the screen, used for positions and areas.</summary>
                /// <remarks>Percent is used instead of pixels, so the game looks the same on every screen size.</remarks>
                public const double MAX_PERCENT = 100;

                /// <summary>The position a new category receiver gets: the middle of the screen, in percent.</summary>
                public const double DEFAULT_RECEIVER_POSITION_PERCENT = 50;

                /// <summary>The size a new category receiver or item gets, in percent of its normal size.</summary>
                public const int DEFAULT_SCALE_PERCENT = 100;

                /// <summary>The smallest size of a category receiver or item, in percent of its normal size.</summary>
                public const int MIN_SCALE_PERCENT = 60;

                /// <summary>The largest size of a category receiver or item, in percent of its normal size.</summary>
                public const int MAX_SCALE_PERCENT = 150;

                /// <summary>The default number of times an item appears in each interval.</summary>
                /// <remarks>Used by the <c>CategoryItemEntity</c>.</remarks>
                public const int DEFAULT_SPAWN_COUNT = 1;

                /// <summary>The smallest number of times an item can appear in each interval.</summary>
                public const int MIN_SPAWN_COUNT = 1;

                /// <summary>The largest number of times an item can appear in each interval.</summary>
                public const int MAX_SPAWN_COUNT = 20;

                /// <summary>The default length of the interval in seconds.</summary>
                public const int DEFAULT_SPAWN_INTERVAL_SECONDS = 10;

                /// <summary>The shortest allowed interval in seconds.</summary>
                public const int MIN_SPAWN_INTERVAL_SECONDS = 1;

                /// <summary>The longest allowed interval in seconds.</summary>
                public const int MAX_SPAWN_INTERVAL_SECONDS = 120;

                /// <summary>The default game duration in seconds.</summary>
                public const int DEFAULT_GAME_DURATION_SECONDS = 60;

                /// <summary>The shortest allowed game duration in seconds.</summary>
                public const int MIN_GAME_DURATION_SECONDS = 30;

                /// <summary>The longest allowed game duration in seconds.</summary>
                public const int MAX_GAME_DURATION_SECONDS = 600;

                /// <summary>
                /// The last seconds of a round where no new items appear, so the last item can still be sorted.
                /// </summary>
                public const int NO_SPAWN_SECONDS_AT_END = 3;

                /// <summary>Points for an item thrown in the right bin.</summary>
                public const int POINTS_PER_CORRECT_ITEM = 10;

                /// <summary>Points taken away for an item thrown in the wrong bin. The score may go below zero.</summary>
                public const int POINTS_PER_WRONG_ITEM = 10;

                /// <summary>The fewest plays needed before a game's difficulty is judged. Fewer plays say too little.</summary>
                public const int MIN_PLAYS_FOR_DIFFICULTY = 10;

                /// <summary>An average score below this percent of the max score means the game is too hard.</summary>
                public const double TOO_HARD_BELOW_PERCENT = 40;

                /// <summary>If more than this percent of the plays reach the max score, the game is too easy.</summary>
                public const double TOO_EASY_MAX_SCORE_ABOVE_PERCENT = 40;

                /// <summary>How many plays the highscore list shows.</summary>
                public const int LEADERBOARD_SIZE = 10;

                /// <summary>
                /// The highscore list only shows plays from the last hours, so new players get a chance.
                /// No highscores are deleted; it is only a filter.
                /// </summary>
                public const int LEADERBOARD_WINDOW_HOURS = 3;

                /// <summary>Seconds without a touch before the screen resets and goes back to the start.</summary>
                public const int IDLE_TIMEOUT_SECONDS = 120;

                /// <summary>The youngest allowed player age entered on a kiosk.</summary>
                public const int MIN_PLAYER_AGE = 1;

                /// <summary>The oldest allowed player age entered on a kiosk.</summary>
                public const int MAX_PLAYER_AGE = 120;
        }
}

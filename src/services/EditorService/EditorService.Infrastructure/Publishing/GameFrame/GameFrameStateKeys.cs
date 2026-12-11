namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// The names of the values the screen keeps in its state while a visitor plays.
        /// ScreenServer reads and writes the same names, so they must match exactly.
        /// </summary>
        public static class GameFrameStateKeys
        {
                // ---------- Set by EditorService when the game is published ----------

                public const string GAME_ID = "gameId";

                public const string ROLLING_WINDOW_HOURS = "rollingWindowHours";

                public const string TOP_N = "topN";

                // ---------- Set by the visitor and the game ----------

                public const string PLAYER_NAME = "playerName";

                public const string PLAYER_AGE = "playerAge";

                public const string SCORE = "score";

                public const string ITEM_THROWS = "itemThrows";

                public const string IS_TIMED_OUT = "isTimedOut";

                public const string IS_GUEST_ACTIVE = "isGuestActive";

                // ---------- Written back by ScreenServer ----------

                public const string PLAYER_RANK = "playerRank";

                public const string LEADERBOARD = "leaderboard";

                public const string BEST_AGE_GROUP = "bestAgeGroup";

                public const string IS_OFFLINE = "isOffline";

                public const string IS_PLAYER_NAME_VALID = "isPlayerNameValid";

                public const string PLAYER_NAME_ERROR = "playerNameError";
        }
}

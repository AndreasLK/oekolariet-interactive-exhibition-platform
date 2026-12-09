namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// The names of the five views in the frame. Navigate actions use them to move between views,
        /// so they are kept in one place instead of as text in many actions.
        /// </summary>
        public static class GameFrameViews
        {
                /// <summary>1. The start: top 10 and the best age group. The screen comes back here when idle.</summary>
                public const string HIGHSCORE = "highscore";

                /// <summary>2. The visitor writes their name and age.</summary>
                public const string PLAYER = "player";

                /// <summary>3. The game itself.</summary>
                public const string GAME = "game";

                /// <summary>4. The score and the place on the highscore list.</summary>
                public const string RESULT = "result";

                /// <summary>5. "Er det stadig …?" before a new game.</summary>
                public const string SAME_PLAYER = "samePlayer";
        }
}

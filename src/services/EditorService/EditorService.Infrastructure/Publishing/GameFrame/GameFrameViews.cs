namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// The names of the three views in the kiosk frame. Navigate actions use them to move between views,
        /// so they are kept in one place instead of repeated as raw strings across actions.
        /// </summary>
        public static class GameFrameViews
        {
                /// <summary>
                /// 1. The start and post-game screen: Top 10 leaderboard (highlighting the just-finished player
                /// or appending an 11th row with their rank when outside Top 10), best age group, and "Start spil".
                /// The screen returns here after every round and after idle timeout.
                /// </summary>
                public const string HIGHSCORE = "highscore";

                /// <summary>2. The visitor enters their name and age before starting a round.</summary>
                public const string PLAYER = "player";

                /// <summary>3. The active game view.</summary>
                public const string GAME = "game";
        }
}

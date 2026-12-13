namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// The fixed Danish texts in the frame around every game. Employees cannot change them in the editor;
        /// if the copy changes, it is updated here in one place.
        /// <c>{{name}}</c> tokens are interpolated by the kiosk runtime from state (e.g. <c>{{topN}}</c>).
        /// </summary>
        public static class GameFrameTexts
        {
                // ---------- 1. Highscore (start and post-game screen) ----------

                /// <summary>Heading over the highscore list. The numbers come from state so they follow DomainConstants.</summary>
                public const string HIGHSCORE_HEADING = "Top {{topN}} de sidste {{rollingWindowHours}} timer";

                /// <summary>Shown when nobody has played in the rolling time window.</summary>
                public const string HIGHSCORE_EMPTY = "Ingen har spillet endnu. Bliv den første!";

                /// <summary>Button on the start screen that resets any prior session state and opens player entry.</summary>
                public const string START_GAME = "Start spil";

                /// <summary>Otto's speech bubble when the best age group is known.</summary>
		public const string OTTO_BEST_AGE_GROUP = "Hej du! Vidste du, at dem der er bedst til at sortere i dette spil, er mellem {{bestAgeGroup}} år?";

                /// <summary>Otto's speech bubble when there are no stats yet or the screen is offline.</summary>
                public const string OTTO_GREETING = "Hej du! Kan du slå highscoren?";

                /// <summary>Alternative text for the waving Otto Odder image.</summary>
		public const string OTTO_ALT = "Otto Odder vinker";

                // ---------- 2. Name and age ----------

                /// <summary>Heading over the on-screen keyboard.</summary>
                public const string NAME_HEADING = "Hvad hedder du?";

                /// <summary>Placeholder text inside the empty name field.</summary>
                public const string NAME_PLACEHOLDER = "Skriv dit navn";

                /// <summary>Label above the required age field.</summary>
                public const string AGE_LABEL = "Hvor gammel er du?";

                /// <summary>Button that starts the round once age has been entered.</summary>
                public const string START = "Start";

                /// <summary>Keyboard button that clears the entire name.</summary>
                public const string KEYBOARD_CLEAR = "Slet alt";

                /// <summary>Keyboard button that closes the keyboard when the name is entered.</summary>
                public const string KEYBOARD_DONE = "Færdig";
        }
}

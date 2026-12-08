using System;

namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// The fixed Danish texts in the frame around every game. Mette cannot change them in the editor;
        /// if the PO wants other words, they are changed here.
        /// {{name}} is filled in by the screen from its state, e.g. {{playerName}}.
        /// </summary>
        public static class GameFrameTexts
        {
                // ---------- 1. Highscore (start) ----------

                /// <summary>Heading over the highscore list. The numbers come from the state, so they follow DomainConstants.</summary>
                public const string HIGHSCORE_HEADING = "Top {{topN}} de sidste {{rollingWindowHours}} timer";

                /// <summary>Shown when nobody has played in the period.</summary>
                public const string HIGHSCORE_EMPTY = "Ingen har spillet endnu. Bliv den første!";

                /// <summary>The age group that does best over all plays. Hidden when the screen is offline.</summary>
                public const string BEST_AGE_GROUP = "Bedste aldersgruppe: {{bestAgeGroup}} år";

                /// <summary>Button that starts a new player.</summary>
                public const string START_GAME = "Start spil";

                // ---------- 2. Name and age ----------

                /// <summary>Heading over the keyboard.</summary>
                public const string NAME_HEADING = "Hvad hedder du?";

                /// <summary>Text in the empty name field.</summary>
                public const string NAME_PLACEHOLDER = "Skriv dit navn";

                /// <summary>Label on the age field. The age is required.</summary>
                public const string AGE_LABEL = "Hvor gammel er du?";

                /// <summary>Button that starts the game with the name.</summary>
                public const string START = "Start";

                /// <summary>Button that starts the game without a name. The visitor does not come on the highscore list.</summary>
                public const string PLAY_WITHOUT_NAME = "Spil uden navn";

                /// <summary>Keyboard button that clears the whole name.</summary>
                public const string KEYBOARD_CLEAR = "Slet alt";

                /// <summary>Keyboard button that closes the keyboard when the name is written.</summary>
                public const string KEYBOARD_DONE = "Færdig";

                // ---------- 4. Result ----------

                /// <summary>Heading after the game.</summary>
                public const string RESULT_HEADING = "Godt klaret, {{playerName}}!";

                /// <summary>Heading after the game when the visitor played without a name.</summary>
                public const string RESULT_HEADING_NO_NAME = "Godt klaret!";

                /// <summary>The score.</summary>
                public const string RESULT_SCORE = "Du fik {{score}} point";

                /// <summary>The place on the highscore list for the same period as the list.</summary>
                public const string RESULT_RANK = "Du er nr. {{playerRank}} de sidste {{rollingWindowHours}} timer";

                /// <summary>Button that asks whether it is the same player.</summary>
                public const string PLAY_AGAIN = "Spil igen";

                // ---------- 5. Same player? ----------

                /// <summary>Question before a new game.</summary>
                public const string SAME_PLAYER_QUESTION = "Er det stadig {{playerName}}?";

                /// <summary>Yes: the game starts again with the same name and age.</summary>
                public const string SAME_PLAYER_YES = "Ja, spil igen";

                /// <summary>No: a new player writes their name and age.</summary>
                public const string SAME_PLAYER_NO = "Nej, ny spiller";
        }
}

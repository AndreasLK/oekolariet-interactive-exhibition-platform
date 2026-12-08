using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// Layout and text sizes for the frame. Sizes are in cqmin (percent of the screen's shortest side),
        /// so the frame looks the same on a small and a large screen.
        /// </summary>
        public static class GameFrameStyles
        {
                /// <summary>A whole view: fills the screen, with everything centered and some air around it.</summary>
                public static readonly IReadOnlyDictionary<string, string> SCREEN = new Dictionary<string, string>
                {
                        ["FlexGrow"] = "1",
                        ["AlignItems"] = "center",
                        ["JustifyContent"] = "center",
                        ["Padding"] = "4cqmin",
                        ["Gap"] = "2.6cqmin"
                };

                /// <summary>A row of buttons.</summary>
                public static readonly IReadOnlyDictionary<string, string> BUTTON_ROW = new Dictionary<string, string>
                {
                        ["Gap"] = "2.5cqmin",
                        ["JustifyContent"] = "center"
                };

                /// <summary>The big heading, e.g. the game's title or "Godt klaret, Sofie!".</summary>
                public static readonly IReadOnlyDictionary<string, string> TITLE = new Dictionary<string, string>
                {
                        ["FontSize"] = "6cqmin",
                        ["FontWeight"] = "800",
                        ["TextColor"] = GameFrameTheme.HEADING
                };

                /// <summary>A smaller heading, e.g. "Hvad hedder du?".</summary>
                public static readonly IReadOnlyDictionary<string, string> HEADING = new Dictionary<string, string>
                {
                        ["FontSize"] = "3.4cqmin",
                        ["FontWeight"] = "700",
                        ["TextColor"] = GameFrameTheme.HEADING
                };

                /// <summary>Normal text, e.g. "Top 10 de sidste 3 timer".</summary>
                public static readonly IReadOnlyDictionary<string, string> BODY = new Dictionary<string, string>
                {
                        ["FontSize"] = "2.4cqmin",
                        ["TextColor"] = GameFrameTheme.TEXT_MUTED
                };

                /// <summary>A yellow label, e.g. the best age group or the place on the list.</summary>
                public static readonly IReadOnlyDictionary<string, string> BADGE = new Dictionary<string, string>
                {
                        ["BackgroundColor"] = GameFrameTheme.BADGE,
                        ["TextColor"] = GameFrameTheme.BADGE_TEXT,
                        ["Padding"] = "1cqmin 2.5cqmin",
                        ["BorderRadius"] = "999px",
                        ["FontSize"] = "2.2cqmin",
                        ["FontWeight"] = "700"
                };

                /// <summary>Button text size. The button's own padding and shape come from ALKsPersonalUI.</summary>
                public static readonly IReadOnlyDictionary<string, string> BUTTON = new Dictionary<string, string>
                {
                        ["FontSize"] = "3cqmin"
                };

                /// <summary>The highscore list: a fixed width in the middle, with text that grows with the screen.</summary>
                public static readonly IReadOnlyDictionary<string, string> LEADERBOARD = new Dictionary<string, string>
                {
                        ["Width"] = "60cqmin",
                        ["FontSize"] = "2.4cqmin"
                };

                /// <summary>The on-screen keyboard: wide enough for children's fingers, but not the whole screen.</summary>
                public static readonly IReadOnlyDictionary<string, string> KEYBOARD = new Dictionary<string, string>
                {
                        ["Width"] = "80cqmin",
                        ["FontSize"] = "2.6cqmin"
                };

                /// <summary>The age field, with numbers big enough to read from a step away.</summary>
                public static readonly IReadOnlyDictionary<string, string> NUMBER_INPUT = new Dictionary<string, string>
                {
                        ["FontSize"] = "3cqmin"
                };

                /// <summary>The area around the game: grows to fill the whole frame, so the game gets a height to fill.</summary>
                public static readonly IReadOnlyDictionary<string, string> GAME_AREA = new Dictionary<string, string>
                {
                        ["FlexGrow"] = "1",
                        ["Height"] = "100%"
                };
        }
}

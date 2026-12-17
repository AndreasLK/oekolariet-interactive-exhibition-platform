using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// Layout and text sizes for the shared kiosk frame views (highscore start/post-game screen and player setup).
        /// </summary>
        /// <remarks>
        /// Every measurement uses <c>cqmin</c> (1% of the enclosing <c>AspectRatioFrame</c>'s shortest side) rather than
        /// fixed <c>px</c> or <c>rem</c> units. Because the frame's shortest side is always 100cqmin tall on landscape
        /// screens, keeping the sum of vertical paddings, gaps, and control heights comfortably under 100cqmin guarantees
        /// that buttons and inputs never get clipped off the bottom when the browser or monitor is resized.
        /// </remarks>
        public static class GameFrameStyles
        {
                /// <summary>
                /// Default vertical gap between stacked elements inside a full-screen frame view.
                /// Passed to <c>Column</c> nodes instead of a fixed <c>rem</c> value so spacing shrinks proportionally on small frames.
                /// </summary>
                public const string VIEW_GAP = "1.6cqmin";

                /// <summary>
                /// Default horizontal gap between side-by-side action buttons in a <c>Row</c> node.
                /// </summary>
                public const string BUTTON_ROW_GAP = "2cqmin";

                /// <summary>
                /// Root container for a full-screen view: fills the aspect-ratio frame, centers content, and reserves
                /// compact container-relative padding and gaps so tall views (such as the on-screen keyboard + age input) fit cleanly.
                /// </summary>
                public static readonly IReadOnlyDictionary<string, string> SCREEN = new Dictionary<string, string>
                {
                        ["FlexGrow"] = "1",
                        ["Height"] = "100%",
                        ["Width"] = "100%",
                        ["AlignItems"] = "center",
                        ["JustifyContent"] = "center",
                        ["Padding"] = "2.5cqmin",
                        ["Gap"] = VIEW_GAP
                };

                /// <summary>A horizontal row of action buttons centered below inputs.</summary>
                public static readonly IReadOnlyDictionary<string, string> BUTTON_ROW = new Dictionary<string, string>
                {
                        ["Gap"] = BUTTON_ROW_GAP,
                        ["JustifyContent"] = "center"
                };

                /// <summary>The primary display heading, e.g. the game's title on the start screen.</summary>
                public static readonly IReadOnlyDictionary<string, string> TITLE = new Dictionary<string, string>
                {
                        ["FontSize"] = "4.8cqmin",
                        ["FontWeight"] = "800",
                        ["TextColor"] = GameFrameTheme.HEADING
                };

                /// <summary>A secondary section heading, e.g. "Hvad hedder du?" or "Hvor gammel er du?".</summary>
                public static readonly IReadOnlyDictionary<string, string> HEADING = new Dictionary<string, string>
                {
                        ["FontSize"] = "2.8cqmin",
                        ["FontWeight"] = "700",
                        ["TextColor"] = GameFrameTheme.HEADING
                };

                /// <summary>Normal supporting body text, e.g. "Top 10 de sidste 3 timer".</summary>
                public static readonly IReadOnlyDictionary<string, string> BODY = new Dictionary<string, string>
                {
                        ["FontSize"] = "2.1cqmin",
                        ["TextColor"] = GameFrameTheme.TEXT_MUTED
                };

                /// <summary>Validation error pill shown on the player entry screen when the entered name is not approved.</summary>
                public static readonly IReadOnlyDictionary<string, string> ERROR = new Dictionary<string, string>
                {
                        ["BackgroundColor"] = GameFrameTheme.ERROR_BACKGROUND,
                        ["TextColor"] = GameFrameTheme.ERROR_TEXT,
                        ["Padding"] = "0.8cqmin 2cqmin",
                        ["BorderRadius"] = "999px",
                        ["FontSize"] = "2cqmin",
                        ["FontWeight"] = "700"
                };
                /// <summary>Action button font size scaled to the frame's shortest side.</summary>
		public static readonly IReadOnlyDictionary<string, string> BUTTON = new Dictionary<string, string>
                {
                        ["FontSize"] = "2.4cqmin"
                };

                /// <summary>The large primary start button on the player view, sized to be easy to hit on a touch screen.</summary>
                public static readonly IReadOnlyDictionary<string, string> START_BUTTON = new Dictionary<string, string>
                {
                        ["FontSize"] = "4cqmin",
                        ["Padding"] = "2cqmin 10cqmin",
                        ["MinWidth"] = "34cqmin"
                };

                /// <summary>The highscore leaderboard table: centered width and compact container-relative text size.</summary>
                public static readonly IReadOnlyDictionary<string, string> LEADERBOARD = new Dictionary<string, string>
                {
                        ["Width"] = "60cqmin",
                        ["FontSize"] = "2cqmin"
                };

                /// <summary>The on-screen keyboard: sized to stay touch-friendly while leaving room for the age input and start buttons below it.</summary>
                public static readonly IReadOnlyDictionary<string, string> KEYBOARD = new Dictionary<string, string>
                {
                        ["Width"] = "76cqmin",
                        ["FontSize"] = "2.1cqmin"
                };

                /// <summary>The age number input field, scaled to match surrounding headings and buttons.</summary>
                public static readonly IReadOnlyDictionary<string, string> NUMBER_INPUT = new Dictionary<string, string>
                {
                        ["FontSize"] = "2.4cqmin"
                };

                /// <summary>The container wrapping the active game view: grows to fill 100% of the aspect-ratio frame.</summary>
                public static readonly IReadOnlyDictionary<string, string> GAME_AREA = new Dictionary<string, string>
                {
                        ["FlexGrow"] = "1",
                        ["Width"] = "100%",
                        ["Height"] = "100%"
                };

                /// <summary>The right-hand column on the start screen holding Otto's speech bubble above the mascot.</summary>
		public static readonly IReadOnlyDictionary<string, string> MASCOT = new Dictionary<string, string>
                {
                        ["AlignItems"] = "center",
                        ["Width"] = "36cqmin"
                };

                /// <summary>Horizontal gap between the highscore content and Otto on the start screen.</summary>
		public const string MASCOT_GAP = "6cqmin";

                /// <summary>The left-hand column on the start screen: title, leaderboard, and "Start spil", centered.</summary>
                public static readonly IReadOnlyDictionary<string, string> HIGHSCORE_CONTENT = new Dictionary<string, string>
                {
                        ["AlignItems"] = "center"
                };

                /// <summary>Otto's white rounded speech bubble.</summary>
                public static readonly IReadOnlyDictionary<string, string> SPEECH_BUBBLE = new Dictionary<string, string>
                {
                        ["BackgroundColor"] = GameFrameTheme.SURFACE,
                        ["Border"] = "0.4cqmin solid " + GameFrameTheme.BORDER,
                        ["BorderRadius"] = "3cqmin",
                        ["Padding"] = "2cqmin 2.4cqmin",
                        ["MaxWidth"] = "34cqmin"
                };

                /// <summary>The text inside Otto's speech bubble.</summary>
                public static readonly IReadOnlyDictionary<string, string> SPEECH_TEXT = new Dictionary<string, string>
                {
                        ["FontSize"] = "2.4cqmin",
                        ["FontWeight"] = "700",
                        ["TextColor"] = GameFrameTheme.HEADING
                };

                /// <summary>The waving Otto GIF, sized to its 215x300 aspect ratio, without the image component's default frame.</summary>
		public static readonly IReadOnlyDictionary<string, string> OTTO_IMAGE = new Dictionary<string, string>
                {
                        ["Width"] = "28cqmin",
                        ["Height"] = "39cqmin",
                        ["BackgroundColor"] = "transparent",
                        ["BorderColor"] = "transparent"
                };
        }
}

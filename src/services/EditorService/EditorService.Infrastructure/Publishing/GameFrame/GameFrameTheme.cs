using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// The Økolariet look for the frame: light, green and rounded, so it is inviting for children.
        /// The keys are ALKsPersonalUI's theme properties; the colors are changed here in one place.
        /// </summary>
        public static class GameFrameTheme
        {
                public const string BACKGROUND = "#F6FAF1";
                public const string SURFACE = "#FFFFFF";
                public const string ELEVATED = "#DDEED3";
                public const string BORDER = "#CFE3C4";
                public const string TEXT = "#1E3A1E";
                public const string TEXT_MUTED = "#4E6B4E";
                public const string HEADING = "#1E5631";
                public const string BUTTON = "#2E8B3E";
                public const string BUTTON_TEXT = "#FFFFFF";
                public const string BADGE = "#FFF1C2";
                public const string BADGE_TEXT = "#7A5A00";
                public const string ERROR_BACKGROUND = "#FDECEC";
                public const string ERROR_TEXT = "#B42318";

                /// <summary>The theme overrides sent in the screen document.</summary>
                public static readonly IReadOnlyDictionary<string, string> OVERRIDES = new Dictionary<string, string>
                {
                        ["ApplicationBackgroundColor"] = BACKGROUND,
                        ["SurfaceBackgroundColor"] = BACKGROUND,
                        ["ElevatedBackgroundColor"] = ELEVATED,
                        ["HeaderBackgroundColor"] = SURFACE,
                        ["BorderColor"] = BORDER,
                        ["TextColor"] = TEXT,
                        ["MutedTextColor"] = TEXT_MUTED,
                        ["InverseTextColor"] = BUTTON_TEXT,
                        ["ActionColor"] = BUTTON,
                        ["AccentColor"] = BUTTON,
                        ["MediumBorderRadius"] = "16px",
                        ["LargeBorderRadius"] = "24px"
                };
        }
}

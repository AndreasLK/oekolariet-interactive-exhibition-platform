using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.ScreenDocuments
{
        /// <summary>
        /// The whole document a screen gets: start values, the frame around the views, the first view and all views.
        /// The screen draws it with ALKsPersonalUI's JsonUiRenderer, so the shape follows ALKsPersonalUI's JsonUiDocument.
        /// </summary>
        public sealed record ScreenDocument
        {
                /// <summary>Gets a unique name for the document, e.g. "game-{gameId}".</summary>
                public required string Id { get; init; }

                /// <summary>Gets the title, e.g. the game's title.</summary>
                public required string Title { get; init; }

                /// <summary>Gets the look from ALKsPersonalUI, e.g. "Default".</summary>
                public required string ThemePreset { get; init; }

                /// <summary>Gets the colors and corners that replace the theme preset's, e.g. "ActionColor" = "#2E8B3E". Null keeps the preset.</summary>
                public IReadOnlyDictionary<string, string>? ThemeOverrides { get; init; }

                /// <summary>Gets the values the screen starts with, e.g. playerName = "" and score = 0.</summary>
                public required IReadOnlyDictionary<string, object?> InitialState { get; init; }

                /// <summary>Gets the frame drawn around every view: KioskShell with the idle timeout and the screen format. Its ViewOutlet shows the active view.</summary>
                public UiNode? Shell { get; init; }

                /// <summary>Gets the name of the view the screen starts on, e.g. "highscore".</summary>
                public required string InitialView { get; init; }

                /// <summary>Gets every view by name. Actions move between them with navigate.</summary>
                public required IReadOnlyDictionary<string, UiNode> Views { get; init; }
        }
}

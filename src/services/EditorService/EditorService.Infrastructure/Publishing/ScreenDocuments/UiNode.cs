using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.ScreenDocuments
{
        /// <summary>
        /// One thing on the screen, e.g. a Column, a Text or an ActionButton, with its children and events.
        /// Matches ALKsPersonalUI's JsonUiNode.
        /// </summary>
        public sealed record UiNode
        {
                /// <summary>Gets an optional name for the node, e.g. "best-age-group". Null when it has none.</summary>
                public string? Id { get; init; }

                /// <summary>Gets the ALKsPersonalUI component, e.g. "Column", "Text", "ActionButton" or "KioskShell".</summary>
                public required string Type { get; init; }

                /// <summary>Gets the component's settings as text, e.g. "Gap" = "16px" or "TopCount" = "10". Null when it has none.</summary>
                public IReadOnlyDictionary<string, string>? Props { get; init; }

                /// <summary>Gets the text to show. May hold state values, e.g. "Godt klaret, {{playerName}}!".</summary>
                public string? Text { get; init; }

                /// <summary>Gets the state key an input writes to, e.g. "playerName". Null for nodes that are not inputs.</summary>
                public string? BindKey { get; init; }

                /// <summary>Gets the node's layout and look, e.g. "Padding" = "4cqmin" or "FontSize" = "6cqmin". Null when it has none.</summary>
                public IReadOnlyDictionary<string, string>? Style { get; init; }

                /// <summary>Gets the check that decides if the node is shown, e.g. isOffline is false. Null means always shown.</summary>
                public UiCondition? VisibleWhen { get; init; }

                /// <summary>Gets the check that disables the node, e.g. "Start" while the age is empty. Null means never disabled.</summary>
                public UiCondition? DisabledWhen { get; init; }

                /// <summary>Gets what happens on each event, e.g. "click" = [setState, navigate]. Null when nothing happens.</summary>
                public IReadOnlyDictionary<string, IReadOnlyList<UiAction>>? Events { get; init; }

                /// <summary>Gets named places in the node, e.g. KioskShell's "TopBar". Null when it has none.</summary>
                public IReadOnlyDictionary<string, UiNode>? Slots { get; init; }

                /// <summary>Gets the nodes inside this one. Null when it has none.</summary>
                public IReadOnlyList<UiNode>? Children { get; init; }

                /// <summary>Gets data the component needs that are not simple settings, e.g. SortingGame's targets and items. Null when it has none.</summary>
                public object? Data { get; init; }
        }
}

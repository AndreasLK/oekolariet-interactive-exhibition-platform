using EditorService.Infrastructure.Publishing.ScreenDocuments;
using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.ScreenDocuments.Factories
{
        /// <summary>
        /// Short ways to build the nodes the frame uses most, so the views read like the screen they describe.
        /// The look is passed in as style, so this factory does not depend on one theme.
        /// </summary>
        public static class UiNodeFactory
        {
                /// <summary>A vertical stack of nodes.</summary>
                public static UiNode Column(string gap, IReadOnlyList<UiNode> children, IReadOnlyDictionary<string, string>? style = null)
                {
                        return new UiNode { Type = "Column", Props = new Dictionary<string, string> { ["Gap"] = gap }, Style = style, Children = children };
                }

                /// <summary>A horizontal row of nodes.</summary>
                public static UiNode Row(string gap, IReadOnlyList<UiNode> children, IReadOnlyDictionary<string, string>? style = null)
                {
                        return new UiNode { Type = "Row", Props = new Dictionary<string, string> { ["Gap"] = gap }, Style = style, Children = children };
                }

                /// <summary>A text. May hold state values, e.g. {{playerName}}.</summary>
                public static UiNode Text(string text, string variant = "Body", IReadOnlyDictionary<string, string>? style = null, UiCondition? visibleWhen = null)
                {
                        return new UiNode
                        {
                                Type = "Text",
                                Text = text,
                                Props = new Dictionary<string, string> { ["Variant"] = variant },
                                Style = style,
                                VisibleWhen = visibleWhen
                        };
                }

                /// <summary>A rounded pill button that runs the actions when it is pressed.</summary>
                public static UiNode Button(string text, IReadOnlyList<UiAction> onClick, string variant = "Solid", IReadOnlyDictionary<string, string>? style = null, UiCondition? disabledWhen = null)
                {
                        return new UiNode
                        {
                                Type = "ActionButton",
                                Props = new Dictionary<string, string> { ["Text"] = text, ["Variant"] = variant, ["Shape"] = "Pill" },
                                Style = style,
                                DisabledWhen = disabledWhen,
                                Events = new Dictionary<string, IReadOnlyList<UiAction>> { ["click"] = onClick }
                        };
                }
        }
}

using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.ScreenDocuments.Factories
{
        /// <summary>
        /// Short ways to build the nodes the frame uses most, so the views read like the screen they describe.
        /// </summary>
        public static class UiNodeFactory
        {
                /// <summary>A vertical stack of nodes.</summary>
                public static UiNode Column(string gap, IReadOnlyList<UiNode> children)
                {
                        return new UiNode { Type = "Column", Props = new Dictionary<string, string> { ["Gap"] = gap }, Children = children };
                }

                /// <summary>A horizontal row of nodes.</summary>
                public static UiNode Row(string gap, IReadOnlyList<UiNode> children)
                {
                        return new UiNode { Type = "Row", Props = new Dictionary<string, string> { ["Gap"] = gap }, Children = children };
                }

                /// <summary>A text, e.g. a heading with variant "H2". May hold state values, e.g. {{playerName}}.</summary>
                public static UiNode Text(string text, string variant = "Body", UiCondition? visibleWhen = null)
                {
                        return new UiNode { Type = "Text", Text = text, Props = new Dictionary<string, string> { ["Variant"] = variant }, VisibleWhen = visibleWhen };
                }

                /// <summary>A large button that runs the actions when it is pressed.</summary>
                public static UiNode Button(string text, IReadOnlyList<UiAction> onClick, string variant = "Solid", UiCondition? disabledWhen = null)
                {
                        return new UiNode
                        {
                                Type = "ActionButton",
                                Props = new Dictionary<string, string> { ["Text"] = text, ["Variant"] = variant, ["Size"] = "Large" },
                                DisabledWhen = disabledWhen,
                                Events = new Dictionary<string, IReadOnlyList<UiAction>> { ["click"] = onClick }
                        };
                }
        }
}

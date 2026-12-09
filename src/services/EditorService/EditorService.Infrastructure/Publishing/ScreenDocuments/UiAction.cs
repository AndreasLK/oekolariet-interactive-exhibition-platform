using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.ScreenDocuments
{
        /// <summary>
        /// One thing that happens when an event fires, e.g. setState, navigate, hostCommand or resetSession.
        /// Only the fields the action type needs are set; the rest stay null and are left out of the JSON.
        /// Matches ALKsPersonalUI's JsonUiAction.
        /// </summary>
        public sealed record UiAction
        {
                /// <summary>Gets the kind of action in camelCase, e.g. "setState", "navigate", "hostCommand" or "resetSession".</summary>
                public required string Type { get; init; }

                /// <summary>Gets the state key, for setState and incrementState.</summary>
                public string? Key { get; init; }

                /// <summary>Gets the value to set, for setState.</summary>
                public object? Value { get; init; }

                /// <summary>Gets the view (navigate) or the command (hostCommand), e.g. "result" or "SubmitScore".</summary>
                public string? Target { get; init; }

                /// <summary>Gets the state keys sent with a hostCommand, e.g. ["gameId", "score"].</summary>
                public IReadOnlyList<string>? PayloadKeys { get; init; }

                /// <summary>Gets a check on the state. The action only runs when it is true. Null means it always runs.</summary>
                public UiCondition? When { get; init; }

                /// <summary>Gets how much to add, for incrementState. Null means the library's default of 1.</summary>
                public double? Delta { get; init; }
        }
}

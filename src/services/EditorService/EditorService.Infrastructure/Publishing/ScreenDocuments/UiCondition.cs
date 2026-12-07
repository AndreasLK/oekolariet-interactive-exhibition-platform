namespace EditorService.Infrastructure.Publishing.ScreenDocuments
{
        /// <summary>
        /// A check on a state value. A node with VisibleWhen is only shown when the check is true.
        /// Matches ALKsPersonalUI's JsonUiCondition.
        /// </summary>
        public sealed record UiCondition
        {
                /// <summary>Gets the state key to check, e.g. "isOffline" or "playerName".</summary>
                public required string Key { get; init; }

                /// <summary>Gets how to check, in camelCase, e.g. "isTrue", "isFalse", "isEmpty", "isNotEmpty" or "equals".</summary>
                public required string Operator { get; init; }

                /// <summary>Gets the value to compare with, for "equals", "greaterThan" and "lessThan". Null for the others.</summary>
                public object? Value { get; init; }
        }
}

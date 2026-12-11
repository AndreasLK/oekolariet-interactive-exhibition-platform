namespace EditorService.Infrastructure.Publishing.ScreenDocuments.Factories
{
        /// <summary>
        /// Short ways to build the actions the frame uses. The type names are camelCase, as ALKsPersonalUI requires.
        /// </summary>
        public static class UiActionFactory
        {
                /// <summary>Goes to another view. With a condition, it only goes there when the condition is true.</summary>
                public static UiAction Navigate(string view, UiCondition? when = null)
                {
                        return new UiAction { Type = "navigate", Target = view, When = when };
                }

                /// <summary>Sets a value in the state. With a condition, it only runs when the condition is true.</summary>
                public static UiAction SetState(string key, object? value, UiCondition? when = null)
                {
                        return new UiAction { Type = "setState", Key = key, Value = value, When = when };
                }

                /// <summary>Asks ScreenServer to do something, sending the named state values with it. With a condition, it only runs when the condition is true.</summary>
                public static UiAction HostCommand(string command, IReadOnlyList<string> payloadKeys, UiCondition? when = null)
                {
                        return new UiAction { Type = "hostCommand", Target = command, PayloadKeys = payloadKeys, When = when };
                }

                /// <summary>Clears the visitor: the state starts over and the first view is shown.</summary>
                public static UiAction ResetSession()
                {
                        return new UiAction { Type = "resetSession" };
                }
        }
}

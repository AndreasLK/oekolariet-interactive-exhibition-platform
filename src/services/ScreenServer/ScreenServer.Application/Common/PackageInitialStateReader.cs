namespace ScreenServer.Application.Common;

using System.Text.Json;

/// <summary>
/// Reads default key-value settings from the active UI package's <c>initialState</c> JSON block
/// and merges them beneath an incoming kiosk host command payload.
/// </summary>
/// <remarks>
/// WHY: When the kiosk browser first loads a game package, <c>KioskPage</c> dispatches startup
/// <c>FetchLeaderboard</c> and <c>FetchStats</c> commands with an empty payload before any user
/// interaction happens. Published games from <c>EditorService</c> store their <c>gameId</c>,
/// <c>rollingWindowHours</c>, and <c>topN</c> inside the document's <c>initialState</c> object.
/// Merging those defaults on the server ensures startup fetches query the real game instead of
/// falling back to <c>ScreenServerOptions.DefaultGameId</c>, while letting explicit payload values
/// from later UI actions always win.
/// </remarks>
public static class PackageInitialStateReader
{
        /// <summary>
        /// JSON property name used by <c>ALKsPersonalUI</c> documents to store startup state values.
        /// </summary>
        private const string PROPERTY_INITIAL_STATE = "initialState";

        /// <summary>
        /// Merges primitive values from <paramref name="implementationJson"/>'s <c>initialState</c>
        /// into <paramref name="payload"/> so missing keys fall back to the active package's defaults.
        /// </summary>
        /// <param name="payload">The command payload sent by the kiosk UI (takes precedence over defaults).</param>
        /// <param name="implementationJson">The active package's JSON document, or <c>null</c> if none is loaded.</param>
        /// <returns>
        /// A dictionary containing all keys from <paramref name="payload"/> plus any missing primitive keys
        /// from <c>initialState</c>. Returns <paramref name="payload"/> unchanged if no defaults exist.
        /// </returns>
        public static IReadOnlyDictionary<string, object?> MergeWithPackageDefaults(
                IReadOnlyDictionary<string, object?> payload,
                string? implementationJson)
        {
                ArgumentNullException.ThrowIfNull(argument: payload);

                // Extract primitive defaults from the active package; if none exist, return the caller's payload as-is.
                Dictionary<string, object?> defaults = ExtractInitialStatePrimitives(implementationJson: implementationJson);

                if (defaults.Count == 0)
                {
                        return payload;
                }

                // Start with package defaults, then overwrite with any explicit values sent by the UI command.
                // Using OrdinalIgnoreCase matches CommandPayloadReader's case-insensitive key lookup behavior.
                Dictionary<string, object?> merged = new(dictionary: defaults, comparer: StringComparer.OrdinalIgnoreCase);

                foreach (KeyValuePair<string, object?> entry in payload)
                {
                        // Only let a non-null explicit value override a package default so an explicit null does not erase gameId.
                        if (entry.Value is not null || !merged.ContainsKey(key: entry.Key))
                        {
                                merged[entry.Key] = entry.Value;
                        }
                }

                return merged;
        }

        /// <summary>
        /// Parses the <c>initialState</c> object (case-insensitively) from a UI document JSON string
        /// and materializes its primitive properties into plain CLR values.
        /// </summary>
        /// <param name="implementationJson">The raw or asset-rewritten UI document JSON.</param>
        /// <returns>
        /// A dictionary of primitive key-value pairs (<see cref="string"/>, <see cref="long"/>,
        /// <see cref="double"/>, <see cref="bool"/>, or <c>null</c>), or an empty dictionary if missing or invalid.
        /// </returns>
        public static Dictionary<string, object?> ExtractInitialStatePrimitives(string? implementationJson)
        {
                Dictionary<string, object?> result = new(comparer: StringComparer.OrdinalIgnoreCase);

                // Guard against empty or unloaded packages before allocating a JSON parser.
                if (string.IsNullOrWhiteSpace(value: implementationJson))
                {
                        return result;
                }

                try
                {
                        // Dispose JsonDocument as soon as we finish copying primitive values so no JsonElement escapes disposal.
                        using JsonDocument document = JsonDocument.Parse(json: implementationJson);

                        if (!TryFindInitialStateObject(root: document.RootElement, initialState: out JsonElement initialState))
                        {
                                return result;
                        }

                        CopyPrimitiveProperties(initialState: initialState, destination: result);
                        return result;
                }
                catch (JsonException)
                {
                        // Malformed package JSON should never crash a leaderboard or stats request; fall back to empty defaults.
                        return result;
                }
        }

        /// <summary>
        /// Searches the root JSON object for an <c>initialState</c> property using case-insensitive matching
        /// so both <c>initialState</c> (camelCase) and <c>InitialState</c> (PascalCase) are supported.
        /// </summary>
        /// <param name="root">The root element of the parsed UI document.</param>
        /// <param name="initialState">When found, receives the <c>initialState</c> JSON object element.</param>
        /// <returns><c>true</c> if a JSON object named <c>initialState</c> was found; otherwise <c>false</c>.</returns>
        private static bool TryFindInitialStateObject(JsonElement root, out JsonElement initialState)
        {
                initialState = default;

                if (root.ValueKind != JsonValueKind.Object)
                {
                        return false;
                }

                // Enumerate top-level properties to match initialState regardless of serializer casing conventions.
                foreach (JsonProperty property in root.EnumerateObject())
                {
                        if (string.Equals(a: property.Name, b: PROPERTY_INITIAL_STATE, comparisonType: StringComparison.OrdinalIgnoreCase)
                                && property.Value.ValueKind == JsonValueKind.Object)
                        {
                                initialState = property.Value;
                                return true;
                        }
                }

                return false;
        }

        /// <summary>
        /// Copies all primitive properties from <paramref name="initialState"/> into <paramref name="destination"/>
        /// as materialized CLR values, skipping nested objects and arrays.
        /// </summary>
        /// <param name="initialState">The <c>initialState</c> JSON object element.</param>
        /// <param name="destination">The dictionary receiving materialized primitive values.</param>
        private static void CopyPrimitiveProperties(JsonElement initialState, Dictionary<string, object?> destination)
        {
                foreach (JsonProperty property in initialState.EnumerateObject())
                {
                        // Skip nested objects/arrays; CommandPayloadReader only consumes scalar primitives like gameId and topN.
                        if (TryMaterializePrimitive(element: property.Value, value: out object? materialized))
                        {
                                destination[property.Name] = materialized;
                        }
                }
        }

        /// <summary>
        /// Converts a scalar <see cref="JsonElement"/> into a standalone CLR value that remains valid
        /// after the owning <see cref="JsonDocument"/> is disposed.
        /// </summary>
        /// <param name="element">The JSON element to materialize.</param>
        /// <param name="value">Receives the materialized CLR value when the element is a supported scalar.</param>
        /// <returns><c>true</c> if <paramref name="element"/> was a scalar primitive; otherwise <c>false</c>.</returns>
        private static bool TryMaterializePrimitive(JsonElement element, out object? value)
        {
                // Materialize integers as long when possible so CommandPayloadReader parses int fields cleanly.
                switch (element.ValueKind)
                {
                        case JsonValueKind.String:
                                value = element.GetString();
                                return true;

                        case JsonValueKind.Number:
                                // Use an explicit if instead of a ternary so integerValue stays boxed as long rather than being promoted to double.
                                if (element.TryGetInt64(value: out long integerValue))
                                {
                                        value = integerValue;
                                        return true;
                                }

                                value = element.GetDouble();
                                return true;

                        case JsonValueKind.True:
                                value = true;
                                return true;

                        case JsonValueKind.False:
                                value = false;
                                return true;

                        case JsonValueKind.Null:
                                value = null;
                                return true;

                        default:
                                value = null;
                                return false;
                }
        }
}


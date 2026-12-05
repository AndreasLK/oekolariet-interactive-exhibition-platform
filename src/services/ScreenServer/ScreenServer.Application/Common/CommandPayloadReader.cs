namespace ScreenServer.Application.Common;

using System.Text.Json;

/// <summary>
/// Extracts strongly typed values from untyped <c>JsonUiHostCommand</c> payload dictionaries.
/// </summary>
public static class CommandPayloadReader
{
        /// <summary>
        /// Resolves a game identifier from <c>gameId</c>, falling back to <paramref name="defaultGameId"/>.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <param name="defaultGameId">Fallback game identifier.</param>
        /// <returns>The parsed or default game identifier.</returns>
        public static Guid ResolveGameId(IReadOnlyDictionary<string, object?> payload, Guid defaultGameId)
        {
                string? rawGameId = ReadString(payload: payload, key: "gameId");
                return Guid.TryParse(input: rawGameId, result: out Guid parsed) ? parsed : defaultGameId;
        }

        /// <summary>
        /// Reads a string value from <paramref name="payload"/>, handling <see cref="JsonElement"/> values.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <param name="key">Target key.</param>
        /// <returns>The string representation if present; otherwise null.</returns>
        public static string? ReadString(IReadOnlyDictionary<string, object?> payload, string key)
        {
                if (!payload.TryGetValue(key: key, value: out object? raw) || raw is null)
                {
                        return null;
                }

                // Deserialized JSON dictionaries arrive from System.Text.Json as boxed JsonElement values, whereas unit tests may pass raw CLR types.
                return raw is JsonElement element ? element.ToString() : raw.ToString();
        }

        /// <summary>
        /// Reads an integer value from <paramref name="payload"/> or returns <paramref name="fallback"/>.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <param name="key">Target key.</param>
        /// <param name="fallback">Default value when missing or unparseable.</param>
        /// <returns>The parsed integer or <paramref name="fallback"/>.</returns>
        public static int ReadInt(IReadOnlyDictionary<string, object?> payload, string key, int fallback)
        {
                if (!payload.TryGetValue(key: key, value: out object? raw) || raw is null)
                {
                        return fallback;
                }

                if (raw is JsonElement element)
                {
                        // Accept both JSON numbers (42) and numeric strings ("42") because JSON UI inputs may bind either form.
                        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(value: out int parsedJson)
                                ? parsedJson
                                : int.TryParse(s: element.ToString(), result: out int parsedText) ? parsedText : fallback;
                }

                return int.TryParse(s: raw.ToString(), result: out int parsed) ? parsed : fallback;
        }

        /// <summary>
        /// Reads a boolean value from <paramref name="payload"/> or returns <paramref name="fallback"/>.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <param name="key">Target key.</param>
        /// <param name="fallback">Default value when missing or unparseable.</param>
        /// <returns>The parsed boolean or <paramref name="fallback"/>.</returns>
        public static bool ReadBool(IReadOnlyDictionary<string, object?> payload, string key, bool fallback)
        {
                if (!payload.TryGetValue(key: key, value: out object? raw) || raw is null)
                {
                        return fallback;
                }

                if (raw is JsonElement element && element.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                        // Handle native JSON booleans directly before falling back to string parsing ("true"/"false").
                        return element.GetBoolean();
                }

                return bool.TryParse(value: raw.ToString(), result: out bool parsed) ? parsed : fallback;
        }
}


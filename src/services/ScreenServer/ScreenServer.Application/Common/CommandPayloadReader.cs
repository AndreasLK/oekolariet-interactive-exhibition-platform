namespace ScreenServer.Application.Common;

using System.Text.Json;

/// <summary>
/// Extracts strongly typed values from untyped <c>JsonUiHostCommand</c> payload dictionaries.
/// </summary>
/// <remarks>
/// WHY: Keeps nullable vs. defaulted parsing explicit (<see cref="ReadNullableInt"/> vs. <see cref="ReadInt"/>)
/// so omitted EditorService parameters stay <see langword="null"/> instead of skewing statistics with fake defaults.
/// </remarks>
public static class CommandPayloadReader
{
        private const string KEY_GAME_ID = "gameId";
        private const string KEY_ROLLING_WINDOW_HOURS = "rollingWindowHours";
        private const string KEY_LAST_HOURS = "lastHours";
        private const string KEY_LEADERBOARD_WINDOW_HOURS = "leaderboardWindowHours";
        private const string KEY_TOP_N = "topN";
        private const string KEY_LEADERBOARD_SIZE = "leaderboardSize";
        private const string KEY_PAGE_SIZE = "pageSize";
        private const int MIN_LEADERBOARD_SIZE = 1;
        private const int MAX_LEADERBOARD_SIZE = 500;

        /// <summary>
        /// Resolves a game identifier from <c>gameId</c>, falling back to <paramref name="defaultGameId"/>.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <param name="defaultGameId">Fallback game identifier.</param>
        /// <returns>The parsed or default game identifier.</returns>
        public static Guid ResolveGameId(IReadOnlyDictionary<string, object?> payload, Guid defaultGameId)
        {
                string? rawGameId = ReadString(payload: payload, key: KEY_GAME_ID);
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
                return ReadNullableInt(payload: payload, key: key) ?? fallback;
        }

        /// <summary>
        /// Reads an optional integer value from <paramref name="payload"/> without inventing a fallback.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <param name="key">Target key.</param>
        /// <returns>The parsed integer, or <see langword="null"/> when absent or unparseable.</returns>
        public static int? ReadNullableInt(IReadOnlyDictionary<string, object?> payload, string key)
        {
                if (!payload.TryGetValue(key: key, value: out object? raw) || raw is null)
                {
                        return null;
                }

                if (raw is JsonElement element)
                {
                        return ParseJsonInt(element: element);
                }

                return int.TryParse(s: raw.ToString(), result: out int parsed) ? parsed : null;
        }

        /// <summary>
        /// Reads an optional rolling window length in hours from EditorService-supplied payload keys.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <returns>The window length in hours when specified; otherwise <see langword="null"/>.</returns>
        public static int? ResolveRollingWindowHours(IReadOnlyDictionary<string, object?> payload)
        {
                return ReadNullableInt(payload: payload, key: KEY_ROLLING_WINDOW_HOURS)
                        ?? ReadNullableInt(payload: payload, key: KEY_LAST_HOURS)
                        ?? ReadNullableInt(payload: payload, key: KEY_LEADERBOARD_WINDOW_HOURS);
        }

        /// <summary>
        /// Reads an optional scoreboard size (<c>topN</c> / <c>leaderboardSize</c> / <c>pageSize</c>) from payload.
        /// </summary>
        /// <param name="payload">Command payload dictionary.</param>
        /// <returns>Clamped positive page size when specified; otherwise <see langword="null"/>.</returns>
        public static int? ResolveLeaderboardSize(IReadOnlyDictionary<string, object?> payload)
        {
                int? rawSize = ReadNullableInt(payload: payload, key: KEY_TOP_N)
                        ?? ReadNullableInt(payload: payload, key: KEY_LEADERBOARD_SIZE)
                        ?? ReadNullableInt(payload: payload, key: KEY_PAGE_SIZE);

                return rawSize.HasValue
                        ? Math.Clamp(value: rawSize.Value, min: MIN_LEADERBOARD_SIZE, max: MAX_LEADERBOARD_SIZE)
                        : null;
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

        private static int? ParseJsonInt(JsonElement element)
        {
                // Parse string tokens early so numeric checks below stay flat at a single nesting level.
                if (element.ValueKind != JsonValueKind.Number)
                {
                        return int.TryParse(s: element.ToString(), result: out int parsedText) ? parsedText : null;
                }

                if (element.TryGetInt32(value: out int parsedJson))
                {
                        return parsedJson;
                }

                // Accept whole-number JSON decimals (e.g. -10.0) produced by serializers while rejecting fractions.
                if (element.TryGetDouble(value: out double parsedDouble)
                        && parsedDouble >= int.MinValue
                        && parsedDouble <= int.MaxValue
                        && Math.Truncate(d: parsedDouble) == parsedDouble)
                {
                        return (int)parsedDouble;
                }

                return null;
        }
}

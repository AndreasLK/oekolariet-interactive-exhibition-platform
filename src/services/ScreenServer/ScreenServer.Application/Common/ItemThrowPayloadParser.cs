namespace ScreenServer.Application.Common;

using System.Collections;
using System.Globalization;
using System.Text.Json;
using HighscoreService.Sdk.Models.Highscores.Requests;

/// <summary>
/// Parses optional per-item throw lists (<c>{ itemId, correct, wrong }</c>) from untyped kiosk command payloads.
/// </summary>
/// <remarks>
/// Trade-off: Handles both <see cref="JsonElement"/> arrays (ASP.NET JSON deserialization) and raw CLR
/// collections (unit tests) case-insensitively, skipping malformed items instead of failing the whole score submit.
/// </remarks>
public static class ItemThrowPayloadParser
{
        private const int MAX_ITEM_ENTRIES = 2_000;
        private const string PRIMARY_PAYLOAD_KEY = "itemThrows";
        private const string FALLBACK_PAYLOAD_KEY = "items";

        /// <summary>
        /// Extracts per-item throw counts from <paramref name="payload"/>, or <see langword="null"/> if absent.
        /// </summary>
        /// <param name="payload">Kiosk host command payload.</param>
        /// <returns>Parsed list of <see cref="ItemThrowRequest"/>, or <see langword="null"/> when omitted/empty.</returns>
        public static IReadOnlyList<ItemThrowRequest>? Parse(IReadOnlyDictionary<string, object?> payload)
        {
                if (!TryGetRawCollection(payload: payload, rawCollection: out object? rawCollection) || rawCollection is null)
                {
                        return null;
                }

                List<ItemThrowRequest> parsed = rawCollection switch
                {
                        JsonElement element => ParseJsonElementArray(element: element),
                        IEnumerable<ItemThrowRequest> typed => [.. typed.Take(count: MAX_ITEM_ENTRIES)],
                        IEnumerable enumerable => ParseClrEnumerable(enumerable: enumerable),
                        _ => []
                };

                return parsed.Count == 0 ? null : parsed;
        }

        private static bool TryGetRawCollection(
                IReadOnlyDictionary<string, object?> payload,
                out object? rawCollection)
        {
                if (TryGetIgnoreCase(dictionary: payload, targetKey: PRIMARY_PAYLOAD_KEY, value: out rawCollection))
                {
                        return true;
                }

                return TryGetIgnoreCase(dictionary: payload, targetKey: FALLBACK_PAYLOAD_KEY, value: out rawCollection);
        }

        private static List<ItemThrowRequest> ParseJsonElementArray(JsonElement element)
        {
                if (element.ValueKind != JsonValueKind.Array)
                {
                        return [];
                }

                List<ItemThrowRequest> results = [];
                foreach (JsonElement item in element.EnumerateArray())
                {
                        if (results.Count >= MAX_ITEM_ENTRIES)
                        {
                                break;
                        }

                        if (TryParseJsonObject(item: item, parsed: out ItemThrowRequest? entry) && entry is not null)
                        {
                                results.Add(item: entry);
                        }
                }

                return results;
        }

        private static List<ItemThrowRequest> ParseClrEnumerable(IEnumerable enumerable)
        {
                List<ItemThrowRequest> results = [];
                foreach (object? item in enumerable)
                {
                        if (results.Count >= MAX_ITEM_ENTRIES)
                        {
                                break;
                        }

                        if (item is JsonElement jsonItem && TryParseJsonObject(item: jsonItem, parsed: out ItemThrowRequest? fromJson) && fromJson is not null)
                        {
                                results.Add(item: fromJson);
                                continue;
                        }

                        if (item is IReadOnlyDictionary<string, object?> dict && TryParseDictionary(dict: dict, parsed: out ItemThrowRequest? fromDict) && fromDict is not null)
                        {
                                results.Add(item: fromDict);
                        }
                }

                return results;
        }

        private static bool TryParseJsonObject(JsonElement item, out ItemThrowRequest? parsed)
        {
                parsed = null;
                if (item.ValueKind != JsonValueKind.Object)
                {
                        return false;
                }

                if (!TryGetJsonPropertyIgnoreCase(obj: item, name: "itemId", element: out JsonElement itemIdEl)
                        || !Guid.TryParse(input: itemIdEl.ToString(), result: out Guid itemId)
                        || itemId == Guid.Empty)
                {
                        return false;
                }

                int correct = TryGetJsonPropertyIgnoreCase(obj: item, name: "correct", element: out JsonElement correctEl)
                        ? ParseJsonInt(element: correctEl)
                        : 0;
                int wrong = TryGetJsonPropertyIgnoreCase(obj: item, name: "wrong", element: out JsonElement wrongEl)
                        ? ParseJsonInt(element: wrongEl)
                        : 0;

                parsed = new ItemThrowRequest(
                        ItemId: itemId,
                        Correct: Math.Max(val1: 0, val2: correct),
                        Wrong: Math.Max(val1: 0, val2: wrong));
                return true;
        }

        private static bool TryParseDictionary(IReadOnlyDictionary<string, object?> dict, out ItemThrowRequest? parsed)
        {
                parsed = null;
                string? rawItemId = CommandPayloadReader.ReadString(payload: dict, key: "itemId")
                        ?? CommandPayloadReader.ReadString(payload: dict, key: "ItemId");

                if (!Guid.TryParse(input: rawItemId, result: out Guid itemId) || itemId == Guid.Empty)
                {
                        return false;
                }

                int correct = TryGetIgnoreCase(dictionary: dict, targetKey: "correct", value: out object? rawCorrect)
                        ? ParseObjectInt(raw: rawCorrect)
                        : 0;
                int wrong = TryGetIgnoreCase(dictionary: dict, targetKey: "wrong", value: out object? rawWrong)
                        ? ParseObjectInt(raw: rawWrong)
                        : 0;

                parsed = new ItemThrowRequest(
                        ItemId: itemId,
                        Correct: Math.Max(val1: 0, val2: correct),
                        Wrong: Math.Max(val1: 0, val2: wrong));
                return true;
        }

        private static bool TryGetJsonPropertyIgnoreCase(JsonElement obj, string name, out JsonElement element)
        {
                foreach (JsonProperty property in obj.EnumerateObject())
                {
                        if (string.Equals(a: property.Name, b: name, comparisonType: StringComparison.OrdinalIgnoreCase))
                        {
                                element = property.Value;
                                return true;
                        }
                }

                element = default;
                return false;
        }

        private static bool TryGetIgnoreCase(
                IReadOnlyDictionary<string, object?> dictionary,
                string targetKey,
                out object? value)
        {
                if (dictionary.TryGetValue(key: targetKey, value: out value))
                {
                        return true;
                }

                foreach (KeyValuePair<string, object?> pair in dictionary)
                {
                        if (string.Equals(a: pair.Key, b: targetKey, comparisonType: StringComparison.OrdinalIgnoreCase))
                        {
                                value = pair.Value;
                                return true;
                        }
                }

                value = null;
                return false;
        }

        private static int ParseJsonInt(JsonElement element)
        {
                if (element.ValueKind == JsonValueKind.Number)
                {
                        if (element.TryGetInt32(value: out int parsed))
                        {
                                return parsed;
                        }

                        if (element.TryGetDouble(value: out double doubleVal)
                                && doubleVal >= int.MinValue
                                && doubleVal <= int.MaxValue)
                        {
                                return (int)Math.Truncate(d: doubleVal);
                        }
                }

                return int.TryParse(s: element.ToString(), style: NumberStyles.Integer, provider: CultureInfo.InvariantCulture, result: out int textParsed)
                        ? textParsed
                        : 0;
        }

        private static int ParseObjectInt(object? raw)
        {
                if (raw is null)
                {
                        return 0;
                }

                if (raw is JsonElement element)
                {
                        return ParseJsonInt(element: element);
                }

                return int.TryParse(s: raw.ToString(), style: NumberStyles.Integer, provider: CultureInfo.InvariantCulture, result: out int parsed)
                        ? parsed
                        : 0;
        }
}


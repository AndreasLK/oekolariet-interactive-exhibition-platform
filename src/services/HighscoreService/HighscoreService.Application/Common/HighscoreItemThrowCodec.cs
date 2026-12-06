using System.Text.Json;
using HighscoreService.Domain.Entities;
using HighscoreService.Facade.Dtos;

namespace HighscoreService.Application.Common
{
        /// <summary>
        /// Serializes and compares <see cref="HighscoreItemThrow"/> collections for relational column storage.
        /// </summary>
        /// <remarks>
        /// NON-STANDARD DECISION: Persists item throws as a single nullable JSON column (<c>ItemThrowsJson</c>)
        /// on <c>Highscores</c> instead of a normalized <c>HighscoreItemThrows</c> child table.
        /// Gain: Zero FK joins, no missed <c>.Include()</c> calls during sync, and no SQLite pruning FK failures.
        /// Loss: Individual <c>ItemId</c> rows cannot be SQL-indexed and are aggregated in memory per game.
        /// </remarks>
        public static class HighscoreItemThrowCodec
        {
                /// <summary>
                /// Serializes a list of <see cref="HighscoreItemThrow"/> entries to JSON, or <see langword="null"/> when empty.
                /// </summary>
                /// <param name="itemThrows">The item throw list.</param>
                /// <returns>Compact JSON payload, or <see langword="null"/> when no throws were recorded.</returns>
                public static string? Serialize(IReadOnlyList<HighscoreItemThrow>? itemThrows)
                {
                        if (itemThrows is null || itemThrows.Count == 0)
                        {
                                return null;
                        }

                        ItemThrowDto[] dtos =
                        [
                                .. itemThrows.Select(selector: entry => new ItemThrowDto(
                                        ItemId: entry.ItemId,
                                        Correct: entry.Correct,
                                        Wrong: entry.Wrong))
                        ];

                        return JsonSerializer.Serialize(value: dtos);
                }

                /// <summary>
                /// Deserializes stored JSON into validated <see cref="HighscoreItemThrow"/> instances.
                /// </summary>
                /// <param name="json">Stored JSON string, or <see langword="null"/>.</param>
                /// <returns>A read-only list of item throws (empty when <paramref name="json"/> is blank).</returns>
                public static IReadOnlyList<HighscoreItemThrow> Deserialize(string? json)
                {
                        if (string.IsNullOrWhiteSpace(value: json))
                        {
                                return [];
                        }

                        ItemThrowDto[]? dtos = JsonSerializer.Deserialize<ItemThrowDto[]>(json: json);
                        if (dtos is null || dtos.Length == 0)
                        {
                                return [];
                        }

                        return
                        [
                                .. dtos.Select(selector: dto => HighscoreItemThrow.Create(
                                        itemId: dto.ItemId,
                                        correct: dto.Correct,
                                        wrong: dto.Wrong))
                        ];
                }

                /// <summary>
                /// Compares two item-throw lists for structural value equality.
                /// </summary>
                /// <param name="left">Left list.</param>
                /// <param name="right">Right list.</param>
                /// <returns><see langword="true"/> if both contain identical entries in order.</returns>
                public static bool AreEqual(
                        IReadOnlyList<HighscoreItemThrow>? left,
                        IReadOnlyList<HighscoreItemThrow>? right)
                {
                        IReadOnlyList<HighscoreItemThrow> normalizedLeft = left ?? [];
                        IReadOnlyList<HighscoreItemThrow> normalizedRight = right ?? [];
                        return normalizedLeft.SequenceEqual(second: normalizedRight);
                }

                /// <summary>
                /// Computes an order-sensitive hash code for change tracking.
                /// </summary>
                /// <param name="itemThrows">The item throw list.</param>
                /// <returns>Combined hash code.</returns>
                public static int ComputeHashCode(IReadOnlyList<HighscoreItemThrow>? itemThrows)
                {
                        if (itemThrows is null || itemThrows.Count == 0)
                        {
                                return 0;
                        }

                        HashCode hash = new();
                        foreach (HighscoreItemThrow entry in itemThrows)
                        {
                                hash.Add(value: entry);
                        }

                        return hash.ToHashCode();
                }

                /// <summary>
                /// Creates an immutable snapshot copy for EF Core change tracking.
                /// </summary>
                /// <param name="itemThrows">Source list.</param>
                /// <returns>Copied list.</returns>
                public static IReadOnlyList<HighscoreItemThrow> Snapshot(IReadOnlyList<HighscoreItemThrow>? itemThrows)
                {
                        return itemThrows is null || itemThrows.Count == 0
                                ? []
                                : [.. itemThrows];
                }
        }
}


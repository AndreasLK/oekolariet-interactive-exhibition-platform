using HighscoreService.Application.Common;
using HighscoreService.Domain.Entities;
using HighscoreService.Domain.Exceptions;

namespace HighscoreService.Tests.Domain
{
        /// <summary>
        /// Verifies negative-score support, per-item throw validation, and JSON codec round-tripping.
        /// </summary>
        public sealed class HighscoreItemThrowsAndNegativeScoreTests
        {
                private const string VALID_MAC = "AA:BB:CC:DD:EE:01";

                /// <summary>
                /// Ensures negative scores (e.g. -10 per wrong throw) are permitted on <see cref="HighscoreEntity"/>.
                /// </summary>
                [Fact]
                public void Create_AllowsNegativeScore_AndPreservesItemThrows()
                {
                        Guid itemA = Guid.CreateVersion7();
                        Guid itemB = Guid.CreateVersion7();
                        IReadOnlyList<HighscoreItemThrow> throws =
                        [
                                HighscoreItemThrow.Create(itemId: itemA, correct: 1, wrong: 4),
                                HighscoreItemThrow.Create(itemId: itemB, correct: 0, wrong: 2)
                        ];

                        HighscoreEntity entity = HighscoreEntity.Create(
                                id: Guid.CreateVersion7(),
                                name: "Klara",
                                age: 11,
                                score: -50,
                                senderMacAddress: VALID_MAC,
                                gameId: Guid.CreateVersion7(),
                                playedAtUtc: DateTimeOffset.UtcNow,
                                isTimedOut: false,
                                rankingAtTimeOfScoring: 1,
                                itemThrows: throws);

                        Assert.Equal(expected: -50, actual: entity.Score);
                        Assert.Equal(expected: 2, actual: entity.ItemThrows.Count);
                        Assert.Equal(expected: 4, actual: entity.ItemThrows[0].Wrong);
                }

                /// <summary>
                /// Ensures unnamed plays with net score 0 still succeed when item throws were recorded.
                /// </summary>
                [Fact]
                public void Create_AllowsUnnamedZeroScore_WhenItemThrowsArePresent()
                {
                        HighscoreItemThrow item = HighscoreItemThrow.Create(
                                itemId: Guid.CreateVersion7(),
                                correct: 1,
                                wrong: 1);

                        HighscoreEntity entity = HighscoreEntity.Create(
                                id: Guid.CreateVersion7(),
                                name: null,
                                age: null,
                                score: 0,
                                senderMacAddress: VALID_MAC,
                                gameId: Guid.CreateVersion7(),
                                playedAtUtc: DateTimeOffset.UtcNow,
                                isTimedOut: false,
                                itemThrows: [item]);

                        Assert.Equal(expected: 0, actual: entity.Score);
                        Assert.Single(collection: entity.ItemThrows);
                }

                /// <summary>
                /// Ensures duplicate <c>ItemId</c> entries within a single play are rejected.
                /// </summary>
                [Fact]
                public void Create_ThrowsDomainValidationException_WhenDuplicateItemIdIsSupplied()
                {
                        Guid duplicateId = Guid.CreateVersion7();
                        IReadOnlyList<HighscoreItemThrow> duplicates =
                        [
                                HighscoreItemThrow.Create(itemId: duplicateId, correct: 2, wrong: 0),
                                HighscoreItemThrow.Create(itemId: duplicateId, correct: 1, wrong: 1)
                        ];

                        Assert.Throws<DomainValidationException>(testCode: () => HighscoreEntity.Create(
                                id: Guid.CreateVersion7(),
                                name: "Bo",
                                age: 10,
                                score: 10,
                                senderMacAddress: VALID_MAC,
                                gameId: Guid.CreateVersion7(),
                                playedAtUtc: DateTimeOffset.UtcNow,
                                itemThrows: duplicates));
                }

                /// <summary>
                /// Ensures <see cref="HighscoreItemThrow.Create"/> rejects empty IDs and negative counts.
                /// </summary>
                [Fact]
                public void ItemThrowCreate_Throws_WhenInvalidInputsProvided()
                {
                        Assert.Throws<DomainValidationException>(testCode: () => HighscoreItemThrow.Create(
                                itemId: Guid.Empty,
                                correct: 1,
                                wrong: 0));
                        Assert.Throws<DomainValidationException>(testCode: () => HighscoreItemThrow.Create(
                                itemId: Guid.CreateVersion7(),
                                correct: -1,
                                wrong: 0));
                        Assert.Throws<DomainValidationException>(testCode: () => HighscoreItemThrow.Create(
                                itemId: Guid.CreateVersion7(),
                                correct: 0,
                                wrong: -1));
                }

                /// <summary>
                /// Verifies JSON codec serialization and deserialization round-trips identically.
                /// </summary>
                [Fact]
                public void Codec_RoundTripsItemThrows_AndReturnsNullWhenEmpty()
                {
                        Assert.Null(@object: HighscoreItemThrowCodec.Serialize(itemThrows: []));
                        Assert.Empty(collection: HighscoreItemThrowCodec.Deserialize(json: null));

                        IReadOnlyList<HighscoreItemThrow> original =
                        [
                                HighscoreItemThrow.Create(itemId: Guid.CreateVersion7(), correct: 5, wrong: 2)
                        ];

                        string? json = HighscoreItemThrowCodec.Serialize(itemThrows: original);
                        IReadOnlyList<HighscoreItemThrow> roundTripped = HighscoreItemThrowCodec.Deserialize(json: json);

                        Assert.True(condition: HighscoreItemThrowCodec.AreEqual(left: original, right: roundTripped));
                }
        }
}


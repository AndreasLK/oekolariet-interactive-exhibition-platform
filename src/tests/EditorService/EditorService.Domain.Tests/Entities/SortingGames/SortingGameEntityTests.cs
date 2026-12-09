using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;
using EditorService.Domain.ValueObjects;
using System;
using System.Collections.Generic;
using System.Text;


namespace EditorService.Domain.Tests.Entities.SortingGames
{
        /// <summary>
        /// Tests the rules of the sorting game: category receivers, category items and publishing.
        /// </summary>
        public class SortingGameEntityTests
        {
                // A fixed point in time, so the tests give the same result every time they run.
                private static readonly DateTimeOffset NOW = new(year: 2026, month: 11, day: 21, hour: 10, minute: 0, second: 0, offset: TimeSpan.Zero);

                private const string ACTOR = "test-user";
                private const string COLOR = "#1D9E75";

                // ---------- Helpers ----------

                /// <summary>Creates a sorting game and takes the lock, so the test can change it.</summary>
                /// <param name="lockToken">The token of the lock that was taken.</param>
                /// <returns>A new sorting game with an active lock.</returns>
                private static SortingGameEntity CreateLockedGame(out Guid lockToken)
                {
                        SortingGameEntity game = SortingGameEntity.Create(title: "Affaldsspil", actorId: ACTOR, now: NOW);
                        lockToken = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);
                        return game;
                }

                // ---------- Creating a sorting game ----------

                /// <summary>A new sorting game has the right type, is a draft and is empty.</summary>
                [Fact]
                public void CreateMakesEmptyDraftSortingGame()
                {
                        // Arrange
                        string title = "Affaldsspil";

                        // Act
                        SortingGameEntity game = SortingGameEntity.Create(title: title, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: GameType.SortingGame, actual: game.Type);
                        Assert.Equal(expected: GameStatus.Draft, actual: game.Status);
                        Assert.Empty(collection: game.CategoryReceivers);
                        Assert.Empty(collection: game.CategoryItems);
                }

                // ---------- Adding a category receiver ----------

                /// <summary>A category receiver with a name and a color is added to the game.</summary>
                [Fact]
                public void AddCategoryReceiverAddsReceiver()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);

                        // Act
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Plast", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Single(collection: game.CategoryReceivers);
                        Assert.Equal(expected: "Plast", actual: receiver.Name);
                        Assert.Equal(expected: COLOR, actual: receiver.Color);
                }

                /// <summary>A category receiver may use an image instead of a color.</summary>
                [Fact]
                public void AddCategoryReceiverAcceptsImageWithoutColor()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        Guid imageId = Guid.NewGuid();

                        // Act
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Plast", color: null, imageId: imageId, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Null(@object: receiver.Color);
                        Assert.Equal(expected: imageId, actual: receiver.ImageId);
                }

                /// <summary>A category receiver must have a color or an image, so the player can see it.</summary>
                /// <summary>A category receiver without a color and an image is allowed. The game shows a default container.</summary>
                [Fact]
                public void AddCategoryReceiverAcceptsNoColorAndNoImage()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);

                        // Act
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Plast", color: null, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Null(@object: receiver.Color);
                        Assert.Null(@object: receiver.ImageId);
                }

                /// <summary>A category receiver must have a name.</summary>
                [Fact]
                public void AddCategoryReceiverThrowsWithEmptyName()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);

                        // Act
                        Action act = () => game.AddCategoryReceiver(name: "  ", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                /// <summary>Nothing can be added without the lock.</summary>
                [Fact]
                public void AddCategoryReceiverThrowsWithoutLock()
                {
                        // Arrange: a new game where nobody has taken the lock
                        SortingGameEntity game = SortingGameEntity.Create(title: "Affaldsspil", actorId: ACTOR, now: NOW);

                        // Act
                        Action act = () => game.AddCategoryReceiver(name: "Plast", color: COLOR, imageId: null, lockToken: Guid.NewGuid(), actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<EditLockRequiredException>(testCode: act);
                }

                // ---------- Adding a category item ----------

                /// <summary>A category item is added and points to its category receiver.</summary>
                [Fact]
                public void AddCategoryItemAddsItemToReceiver()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        CategoryItemEntity item = game.AddCategoryItem(name: "Mælkekarton", explanation: "Skyl den og læg den i pap.", imageId: Guid.NewGuid(), categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Single(collection: game.CategoryItems);
                        Assert.Equal(expected: receiver.Id, actual: item.CategoryReceiverId);
                }

                /// <summary>A category item cannot point to a category receiver that is not in the game.</summary>
                [Fact]
                public void AddCategoryItemThrowsWhenReceiverDoesNotExist()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        Guid unknownReceiverId = Guid.NewGuid();

                        // Act
                        Action act = () => game.AddCategoryItem(name: "Mælkekarton", explanation: "Pap.", imageId: Guid.NewGuid(), categoryReceiverId: unknownReceiverId, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                /// <summary>A category item without an explanation and an image is allowed. The employee can add them later.</summary>
                [Fact]
                public void AddCategoryItemAcceptsNoExplanationAndNoImage()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        CategoryItemEntity item = game.AddCategoryItem(name: "Mælkekarton", explanation: "", imageId: null, categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Null(@object: item.Explanation);
                        Assert.Null(@object: item.ImageId);
                }

                // ---------- Removing ----------

                /// <summary>Removing a category receiver also removes its items, but not the items of other receivers.</summary>
                [Fact]
                public void RemoveCategoryReceiverRemovesItsItems()
                {
                        // Arrange: two receivers with one item each
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        CategoryReceiverEntity plast = game.AddCategoryReceiver(name: "Plast", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        CategoryReceiverEntity pap = game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryItem(name: "Flaske", explanation: "Plast.", imageId: Guid.NewGuid(), categoryReceiverId: plast.Id, lockToken: token, actorId: ACTOR, now: NOW);
                        CategoryItemEntity karton = game.AddCategoryItem(name: "Karton", explanation: "Pap.", imageId: Guid.NewGuid(), categoryReceiverId: pap.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act: remove "Plast"
                        game.RemoveCategoryReceiver(categoryReceiverId: plast.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert: only "Pap" and its item are left
                        CategoryReceiverEntity remainingReceiver = Assert.Single(collection: game.CategoryReceivers);
                        CategoryItemEntity remainingItem = Assert.Single(collection: game.CategoryItems);
                        Assert.Equal(expected: pap.Id, actual: remainingReceiver.Id);
                        Assert.Equal(expected: karton.Id, actual: remainingItem.Id);
                }

                /// <summary>Removing a category receiver that does not exist gives an error.</summary>
                [Fact]
                public void RemoveCategoryReceiverThrowsWhenItDoesNotExist()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        Guid unknownReceiverId = Guid.NewGuid();

                        // Act
                        Action act = () => game.RemoveCategoryReceiver(categoryReceiverId: unknownReceiverId, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                /// <summary>Removing a category item removes only that item.</summary>
                [Fact]
                public void RemoveCategoryItemRemovesItem()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        CategoryItemEntity item = game.AddCategoryItem(name: "Karton", explanation: "Pap.", imageId: Guid.NewGuid(), categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        game.RemoveCategoryItem(categoryItemId: item.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Empty(collection: game.CategoryItems);
                        Assert.Single(collection: game.CategoryReceivers);
                }

                // ---------- Updating ----------

                /// <summary>A category receiver can get a new name and appearance.</summary>
                [Fact]
                public void UpdateCategoryReceiverChangesNameAndAppearance()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Plast", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        Guid imageId = Guid.NewGuid();

                        // Act
                        game.UpdateCategoryReceiver(categoryReceiverId: receiver.Id, name: "Hård plast", color: null, imageId: imageId, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: "Hård plast", actual: receiver.Name);
                        Assert.Null(@object: receiver.Color);
                        Assert.Equal(expected: imageId, actual: receiver.ImageId);
                }

                /// <summary>A category item can get a new name and explanation, but stays in its receiver.</summary>
                [Fact]
                public void UpdateCategoryItemChangesTextButKeepsReceiver()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Mad- og drikkekartoner", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        CategoryItemEntity item = game.AddCategoryItem(name: "Karton", explanation: "Kartoner.", imageId: Guid.NewGuid(), categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);
                        string explanation = "Mælkekartoner har et tyndt lag plast indeni, så de skal i mad- og drikkekartoner og ikke i pap.";

                        // Act
                        game.UpdateCategoryItem(categoryItemId: item.Id, name: "Mælkekarton", explanation: explanation, imageId: item.ImageId, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: "Mælkekarton", actual: item.Name);
                        Assert.Equal(expected: explanation, actual: item.Explanation);
                        Assert.Equal(expected: receiver.Id, actual: item.CategoryReceiverId);
                }

                // ---------- Publishing ----------

                /// <summary>A sorting game without category receivers cannot be published.</summary>
                [Fact]
                public void PublishThrowsWithoutCategoryReceivers()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        Action act = () => game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                /// <summary>A sorting game with a category receiver but no items cannot be published.</summary>
                [Fact]
                public void PublishThrowsWithoutCategoryItems()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        Action act = () => game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                /// <summary>A complete sorting game can be published.</summary>
                [Fact]
                public void PublishSucceedsWhenGameIsComplete()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: token, actorId: ACTOR, now: NOW);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryItem(name: "Karton", explanation: "Pap.", imageId: Guid.NewGuid(), categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: GameStatus.Published, actual: game.Status);
                }

                /// <summary>Adding something to a published game turns it back into a draft.</summary>
                [Fact]
                public void AddingToPublishedGameMakesItDraftAgain()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: token, actorId: ACTOR, now: NOW);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryItem(name: "Karton", explanation: "Pap.", imageId: Guid.NewGuid(), categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);
                        game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        game.AddCategoryReceiver(name: "Plast", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: GameStatus.Draft, actual: game.Status);
                }

                // ---------- Images used by the game ----------

                /// <summary>A game without any images gives an empty list.</summary>
                [Fact]
                public void GetImageIdsIsEmptyWithoutImages()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Pap", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryItem(name: "Karton", explanation: null, imageId: null, categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        IReadOnlyList<Guid> imageIds = game.GetImageIds();

                        // Assert
                        Assert.Empty(collection: imageIds);
                }

                /// <summary>Images on both category receivers and category items are included.</summary>
                [Fact]
                public void GetImageIdsIncludesReceiverAndItemImages()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        Guid receiverImageId = Guid.NewGuid();
                        Guid itemImageId = Guid.NewGuid();
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Pap", color: null, imageId: receiverImageId, lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryItem(name: "Karton", explanation: null, imageId: itemImageId, categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        IReadOnlyList<Guid> imageIds = game.GetImageIds();

                        // Assert
                        Assert.Equal(expected: 2, actual: imageIds.Count);
                        Assert.Contains(expected: receiverImageId, collection: imageIds);
                        Assert.Contains(expected: itemImageId, collection: imageIds);
                }

                /// <summary>An image used on two items is only listed once.</summary>
                [Fact]
                public void GetImageIdsListsSameImageOnce()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid token);
                        Guid sharedImageId = Guid.NewGuid();
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Madaffald", color: COLOR, imageId: null, lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryItem(name: "Banan", explanation: null, imageId: sharedImageId, categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);
                        game.AddCategoryItem(name: "Bananskræl", explanation: null, imageId: sharedImageId, categoryReceiverId: receiver.Id, lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        IReadOnlyList<Guid> imageIds = game.GetImageIds();

                        // Assert
                        Assert.Single(collection: imageIds);
                        Assert.Equal(expected: sharedImageId, actual: imageIds[0]);
                }

                // ---------- Maximum score ----------

                /// <summary>Adds a category and one item that appears count times every intervalSeconds.</summary>
                private static void AddItemThatAppears(SortingGameEntity game, Guid lockToken, int count, int intervalSeconds)
                {
                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(name: "Madaffald", color: COLOR, imageId: null, lockToken: lockToken, actorId: ACTOR, now: NOW);
                        CategoryItemEntity item = game.AddCategoryItem(name: "Bananskræl", explanation: null, imageId: null, categoryReceiverId: receiver.Id, lockToken: lockToken, actorId: ACTOR, now: NOW);
                        game.ChangeCategoryItemSpawnRate(categoryItemId: item.Id, spawnRate: new SpawnRate(count: count, intervalSeconds: intervalSeconds), lockToken: lockToken, actorId: ACTOR, now: NOW);
                }

                /// <summary>A game without items has nothing to sort.</summary>
                [Fact]
                public void CalculateMaxScoreIsZeroWithoutItems()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out _);

                        // Act
                        int maxScore = game.CalculateMaxScore();

                        // Assert
                        Assert.Equal(expected: 0, actual: maxScore);
                }

                /// <summary>
                /// 60 seconds, 3 items every 10 seconds: the window is 57 seconds,
                /// so they appear 5 times, 15 items in all, 150 points.
                /// </summary>
                [Fact]
                public void CalculateMaxScoreCountsEveryItemInTheWindow()
                {
                        // Arrange: a new game lasts 60 seconds
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid lockToken);
                        AddItemThatAppears(game: game, lockToken: lockToken, count: 3, intervalSeconds: 10);

                        // Act
                        int maxScore = game.CalculateMaxScore();

                        // Assert
                        Assert.Equal(expected: 150, actual: maxScore);
                }

                /// <summary>Two items are added up: 15 + 2 items = 170 points.</summary>
                [Fact]
                public void CalculateMaxScoreAddsAllItems()
                {
                        // Arrange: 3 every 10 s gives 15; 1 every 20 s gives 57 / 20 = 2
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid lockToken);
                        AddItemThatAppears(game: game, lockToken: lockToken, count: 3, intervalSeconds: 10);
                        AddItemThatAppears(game: game, lockToken: lockToken, count: 1, intervalSeconds: 20);

                        // Act
                        int maxScore = game.CalculateMaxScore();

                        // Assert
                        Assert.Equal(expected: 170, actual: maxScore);
                }

                /// <summary>
                /// The last 3 seconds do not count: in a 30-second game the window is 27 seconds,
                /// so an item every 30 seconds never appears.
                /// </summary>
                [Fact]
                public void CalculateMaxScoreLeavesOutTheLastSeconds()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid lockToken);
                        game.ChangeDuration(durationSeconds: 30, lockToken: lockToken, actorId: ACTOR, now: NOW);
                        AddItemThatAppears(game: game, lockToken: lockToken, count: 1, intervalSeconds: 30);

                        // Act
                        int maxScore = game.CalculateMaxScore();

                        // Assert
                        Assert.Equal(expected: 0, actual: maxScore);
                }

                // ---------- Difficulty ----------

                /// <summary>
                /// Max score is 150, so 40 % of it is 60.
                /// "Too easy" is decided by how many reach the max score, "too hard" by the average.
                /// The limits themselves are tested, because that is where mistakes usually hide.
                /// </summary>
                [Theory]
                [InlineData(-20, 0, Difficulty.TooHard)]
                [InlineData(59, 0, Difficulty.TooHard)]
                [InlineData(60, 0, Difficulty.Fitting)]
                [InlineData(140, 40, Difficulty.Fitting)]
                [InlineData(140, 41, Difficulty.TooEasy)]
                [InlineData(30, 50, Difficulty.TooEasy)]
                public void RateDifficultyFollowsTheScores(double averageScore, double maxScorePercent, Difficulty expected)
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid lockToken);
                        AddItemThatAppears(game: game, lockToken: lockToken, count: 3, intervalSeconds: 10);

                        // Act
                        Difficulty difficulty = game.RateDifficulty(averageScore: averageScore, maxScorePercent: maxScorePercent, playCount: 10);

                        // Assert
                        Assert.Equal(expected: expected, actual: difficulty);
                }

                /// <summary>With fewer than 10 plays the game is not judged, even if the numbers look clear.</summary>
                [Fact]
                public void RateDifficultyNeedsEnoughPlays()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out Guid lockToken);
                        AddItemThatAppears(game: game, lockToken: lockToken, count: 3, intervalSeconds: 10);

                        // Act
                        Difficulty difficulty = game.RateDifficulty(averageScore: 150, maxScorePercent: 100, playCount: 9);

                        // Assert
                        Assert.Equal(expected: Difficulty.NotEnoughData, actual: difficulty);
                }

                /// <summary>A game without items has max score 0, so it cannot be judged (and we never divide by zero).</summary>
                [Fact]
                public void RateDifficultyNeedsItems()
                {
                        // Arrange
                        SortingGameEntity game = CreateLockedGame(lockToken: out _);

                        // Act
                        Difficulty difficulty = game.RateDifficulty(averageScore: 0, maxScorePercent: 0, playCount: 50);

                        // Assert
                        Assert.Equal(expected: Difficulty.NotEnoughData, actual: difficulty);
                }
        }
}

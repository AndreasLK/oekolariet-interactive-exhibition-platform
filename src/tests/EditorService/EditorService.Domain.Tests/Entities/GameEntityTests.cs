using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;
using EditorService.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;
using EditorService.Domain.Tests.TestDoubles;

namespace EditorService.Domain.Tests.Entities
{
        /// <summary>
        /// Tests the shared rules in GameEntity: creating a game, the edit lock and publishing.
        /// </summary>
        public class GameEntityTests
        {
                // A fixed point in time, so the tests give the same result every time they run.
                private static readonly DateTimeOffset NOW = new(year: 2026, month: 11, day: 20, hour: 10, minute: 0, second: 0, offset: TimeSpan.Zero);

                private const string ACTOR = "test-user";

                // ---------- Creating a game ----------

                /// <summary>A new game gets the title and starts as a draft.</summary>
                [Fact]
                public void CreateSetsTitleAndDraftStatus()
                {
                        // Arrange
                        string title = "Affaldsspil";

                        // Act
                        TestGame game = TestGame.Create(title: title, now: NOW);

                        // Assert
                        Assert.Equal(expected: "Affaldsspil", actual: game.Title);
                        Assert.Equal(expected: GameStatus.Draft, actual: game.Status);
                        Assert.Null(@object: game.PublishedAt);
                }

                /// <summary>Spaces before and after the title are removed.</summary>
                [Fact]
                public void CreateTrimsTitle()
                {
                        // Arrange
                        string title = "  Affaldsspil  ";

                        // Act
                        TestGame game = TestGame.Create(title: title, now: NOW);

                        // Assert
                        Assert.Equal(expected: "Affaldsspil", actual: game.Title);
                }

                /// <summary>An empty title is not allowed.</summary>
                /// <param name="title">An empty or whitespace title.</param>
                [Theory]
                [InlineData("")]
                [InlineData("   ")]
                public void CreateThrowsWhenTitleIsEmpty(string title)
                {
                        // Arrange: the empty title comes from InlineData

                        // Act
                        Action act = () => TestGame.Create(title: title, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                /// <summary>A title longer than 150 characters is not allowed.</summary>
                [Fact]
                public void CreateThrowsWhenTitleIsTooLong()
                {
                        // Arrange
                        string longTitle = new(c: 'a', count: 151);

                        // Act
                        Action act = () => TestGame.Create(title: longTitle, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                // ---------- Taking the lock ----------

                /// <summary>When nobody has the lock, you get it.</summary>
                [Fact]
                public void AcquireLockGivesLockWhenGameIsUnlocked()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);

                        // Act
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Assert
                        Assert.NotEqual(expected: Guid.Empty, actual: token);
                        Assert.True(condition: game.IsLocked(now: NOW));
                        Assert.Equal(expected: "Lise", actual: game.EditLock!.HolderName);
                        Assert.Equal(expected: "PC1", actual: game.EditLock.DeviceName);
                }

                /// <summary>When someone else has the lock, you get an error that says who.</summary>
                [Fact]
                public void AcquireLockThrowsWhenSomeoneElseHoldsTheLock()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        Action act = () => game.AcquireLock(holderName: "Ole", deviceName: "PC2", now: NOW.AddMinutes(minutes: 5));

                        // Assert
                        GameLockedException exception = Assert.Throws<GameLockedException>(testCode: act);
                        Assert.Contains(expectedSubstring: "Lise", actualString: exception.Message);
                        Assert.Contains(expectedSubstring: "PC1", actualString: exception.Message);
                }

                /// <summary>The same person on the same device gets the same lock back.</summary>
                [Fact]
                public void AcquireLockRenewsWhenSameHolderAndDevice()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid firstToken = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        Guid secondToken = game.AcquireLock(holderName: "lise", deviceName: "pc1", now: NOW.AddMinutes(minutes: 10));

                        // Assert
                        Assert.Equal(expected: firstToken, actual: secondToken);
                        Assert.Equal(expected: NOW.AddMinutes(minutes: 25), actual: game.EditLock!.ExpiresAt);
                }

                /// <summary>After 15 minutes the lock has expired, and someone else can take it.</summary>
                [Fact]
                public void AcquireLockSucceedsWhenOldLockHasExpired()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid oldToken = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        Guid newToken = game.AcquireLock(holderName: "Ole", deviceName: "PC2", now: NOW.AddMinutes(minutes: 16));

                        // Assert
                        Assert.NotEqual(expected: oldToken, actual: newToken);
                        Assert.Equal(expected: "Ole", actual: game.EditLock!.HolderName);
                }

                /// <summary>Releasing the lock removes it.</summary>
                [Fact]
                public void ReleaseLockRemovesLock()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        game.ReleaseLock(lockToken: token);

                        // Assert
                        Assert.False(condition: game.IsLocked(now: NOW));
                }

                /// <summary>Renewing an active lock extends expiry without invalidating the concurrency stamp for ongoing edits.</summary>
                [Fact]
                public void RenewLockExtendsExpiryWithoutChangingConcurrencyStamp()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);
                        Guid stampBeforeRenew = game.ConcurrencyStamp;
                        DateTimeOffset renewTime = NOW.AddMinutes(minutes: 5);

                        // Act
                        game.RenewLock(lockToken: token, now: renewTime);

                        // Assert
                        Assert.Equal(expected: renewTime.AddMinutes(minutes: 15), actual: game.EditLock!.ExpiresAt);
                        Assert.Equal(expected: stampBeforeRenew, actual: game.ConcurrencyStamp);
                }

                // ---------- Changing the game ----------

                /// <summary>You cannot change the game without taking the lock first.</summary>
                [Fact]
                public void RenameThrowsWithoutLock()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);

                        // Act
                        Action act = () => game.Rename(title: "Nyt navn", lockToken: Guid.NewGuid(), actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<EditLockRequiredException>(testCode: act);
                }

                /// <summary>You cannot change the game with someone else's token.</summary>
                [Fact]
                public void RenameThrowsWithWrongToken()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        Action act = () => game.Rename(title: "Nyt navn", lockToken: Guid.NewGuid(), actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<EditLockRequiredException>(testCode: act);
                }

                /// <summary>You cannot change the game when your lock has expired.</summary>
                [Fact]
                public void RenameThrowsWhenLockHasExpired()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        Action act = () => game.Rename(title: "Nyt navn", lockToken: token, actorId: ACTOR, now: NOW.AddMinutes(minutes: 16));

                        // Assert
                        Assert.Throws<EditLockRequiredException>(testCode: act);
                }

                /// <summary>With a valid lock, the title is changed.</summary>
                [Fact]
                public void RenameChangesTitleWithValidLock()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        game.Rename(title: "Sortér affaldet", lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: "Sortér affaldet", actual: game.Title);
                }

                /// <summary>A new game is made for a wide 16:9 screen.</summary>
                [Fact]
                public void CreateUsesLandscapeScreenFormat()
                {
                        // Act
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);

                        // Assert
                        Assert.Equal(expected: ScreenFormat.Landscape16x9, actual: game.ScreenFormat);
                }

                /// <summary>With a valid lock, the screen format is changed.</summary>
                [Fact]
                public void ChangeScreenFormatChangesFormatWithValidLock()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        game.ChangeScreenFormat(screenFormat: ScreenFormat.Portrait9x16, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: ScreenFormat.Portrait9x16, actual: game.ScreenFormat);
                }

                /// <summary>You cannot change the screen format without the lock.</summary>
                [Fact]
                public void ChangeScreenFormatThrowsWithoutLock()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);

                        // Act
                        Action act = () => game.ChangeScreenFormat(screenFormat: ScreenFormat.Square1x1, lockToken: Guid.NewGuid(), actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<EditLockRequiredException>(testCode: act);
                }

                /// <summary>A number that is not one of the four formats is refused.</summary>
                [Fact]
                public void ChangeScreenFormatThrowsForUnknownFormat()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        Action act = () => game.ChangeScreenFormat(screenFormat: (ScreenFormat)99, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }

                /// <summary>A new screen format is a change, so a published game becomes a draft again.</summary>
                [Fact]
                public void ChangeScreenFormatMakesPublishedGameDraft()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);
                        game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        game.ChangeScreenFormat(screenFormat: ScreenFormat.Standard4x3, lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: GameStatus.Draft, actual: game.Status);
                }

                // ---------- Publishing ----------

                /// <summary>The template is optional: a game without one can be published.</summary>
                [Fact]
                public void PublishWorksWithoutTemplate()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);

                        // Act
                        game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: GameStatus.Published, actual: game.Status);
                }

                /// <summary>A complete game is published and gets a publish time.</summary>
                [Fact]
                public void PublishSetsStatusAndTime()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);
                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Assert
                        Assert.Equal(expected: GameStatus.Published, actual: game.Status);
                        Assert.Equal(expected: NOW, actual: game.PublishedAt);
                }

                /// <summary>Changing a published game turns it back into a draft, but it keeps its publish time.</summary>
                [Fact]
                public void ChangingPublishedGameMakesItDraftAgain()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);
                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: token, actorId: ACTOR, now: NOW);
                        game.Publish(lockToken: token, actorId: ACTOR, now: NOW);

                        // Act
                        game.Rename(title: "Ny titel", lockToken: token, actorId: ACTOR, now: NOW.AddMinutes(minutes: 1));

                        // Assert
                        Assert.Equal(expected: GameStatus.Draft, actual: game.Status);
                        Assert.NotNull(@object: game.PublishedAt);
                }

                // ---------- Sending to screens ----------

                /// <summary>Creates a test game, takes the lock and publishes it, so it can be sent to screens.</summary>
                /// <returns>A published test game.</returns>
                private static TestGame CreatePublishedGame()
                {
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);
                        Guid token = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);
                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: token, actorId: ACTOR, now: NOW);
                        game.Publish(lockToken: token, actorId: ACTOR, now: NOW);
                        return game;
                }

                /// <summary>Sending to a new screen records the screen, the outcome and the version that was sent.</summary>
                [Fact]
                public void RecordScreenPublicationAddsScreen()
                {
                        // Arrange
                        TestGame game = CreatePublishedGame();
                        Guid screenId = Guid.NewGuid();

                        // Act
                        game.RecordScreenPublication(screenId: screenId, outcome: ScreenPublishOutcome.Delivered, now: NOW);

                        // Assert
                        ScreenPublicationEntity publication = Assert.Single(collection: game.ScreenPublications);
                        Assert.Equal(expected: screenId, actual: publication.ScreenId);
                        Assert.Equal(expected: ScreenPublishOutcome.Delivered, actual: publication.Outcome);
                        Assert.Equal(expected: game.PublishedAt, actual: publication.GameVersion);
                }

                /// <summary>Sending to the same screen again updates its row instead of adding a new one.</summary>
                [Fact]
                public void RecordScreenPublicationUpdatesSameScreen()
                {
                        // Arrange
                        TestGame game = CreatePublishedGame();
                        Guid screenId = Guid.NewGuid();
                        DateTimeOffset later = NOW.AddMinutes(minutes: 5);
                        game.RecordScreenPublication(screenId: screenId, outcome: ScreenPublishOutcome.Offline, now: NOW);

                        // Act
                        game.RecordScreenPublication(screenId: screenId, outcome: ScreenPublishOutcome.Delivered, now: later);

                        // Assert
                        ScreenPublicationEntity publication = Assert.Single(collection: game.ScreenPublications);
                        Assert.Equal(expected: ScreenPublishOutcome.Delivered, actual: publication.Outcome);
                        Assert.Equal(expected: later, actual: publication.SentAt);
                }

                /// <summary>Sending to a screen is not an edit, so the game stays published.</summary>
                [Fact]
                public void RecordScreenPublicationKeepsGamePublished()
                {
                        // Arrange
                        TestGame game = CreatePublishedGame();

                        // Act
                        game.RecordScreenPublication(screenId: Guid.NewGuid(), outcome: ScreenPublishOutcome.Queued, now: NOW);

                        // Assert
                        Assert.Equal(expected: GameStatus.Published, actual: game.Status);
                }

                /// <summary>A draft cannot be on a screen.</summary>
                [Fact]
                public void RecordScreenPublicationThrowsWhenGameIsDraft()
                {
                        // Arrange
                        TestGame game = TestGame.Create(title: "Affaldsspil", now: NOW);

                        // Act
                        Action act = () => game.RecordScreenPublication(screenId: Guid.NewGuid(), outcome: ScreenPublishOutcome.Delivered, now: NOW);

                        // Assert
                        Assert.Throws<DomainValidationException>(testCode: act);
                }
        }
}

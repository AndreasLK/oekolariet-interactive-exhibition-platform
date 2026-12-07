using EditorService.Application.Authorization;
using EditorService.Domain.Entities.SortingGames;

namespace EditorService.Application.Tests.Authorization;

public sealed class GameResourceAccessPolicyTests
{
        private static readonly Guid OWNER_ID = Guid.NewGuid();
        private static readonly Guid OTHER_ID = Guid.NewGuid();

        private static readonly DateTimeOffset NOW =
                new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);


        [Theory]
        [InlineData("EditOwnDraft", true, false, true)]
        [InlineData("EditOwnDraft", false, false, false)]
        [InlineData("EditOwnDraft", true, true, false)]
        [InlineData("EditAnyDraft", false, false, true)]
        [InlineData("EditAnyDraft", false, true, true)]
        [InlineData("", true, false, false)]
        public void EditingRequiresPermissionAndOwnership(
                string permission,
                bool isOwner,
                bool isPublished,
                bool expected)
        {
                // Arrange
                Guid actorId = isOwner ? OWNER_ID : OTHER_ID;

                SortingGameEntity game = CreateGame(
                        owner: OWNER_ID.ToString());

                if (isPublished)
                {
                        PublishGame(game);
                }

                game.AcquireLock(
                        holderName: actorId.ToString(),
                        deviceName: "TestDevice",
                        now: NOW);

                // Act
                bool allowed = GameResourceAccessPolicy.CanAccess(
                        game: game,
                        actorId: actorId,
                        operation: GameResourceOperation.Edit,
                        permissions: Permissions(permission));

                // Assert
                Assert.Equal(expected: expected, actual: allowed);
        }


        [Theory]
        [InlineData(GameResourceOperation.Edit)]
        [InlineData(GameResourceOperation.Publish)]
        [InlineData(GameResourceOperation.Delete)]
        [InlineData(GameResourceOperation.RenewLock)]
        [InlineData(GameResourceOperation.ReleaseLock)]
        public void AnotherAccountsLockCannotBeUsed(
                GameResourceOperation operation)
        {
                // Arrange
                SortingGameEntity game = CreateGame(
                        owner: OWNER_ID.ToString());

                game.AcquireLock(
                        holderName: OWNER_ID.ToString(),
                        deviceName: "OwnerDevice",
                        now: NOW);

                // Act
                bool allowed = GameResourceAccessPolicy.CanAccess(
                        game: game,
                        actorId: OTHER_ID,
                        operation: operation,
                        permissions: Permissions(
                                "EditAnyDraft",
                                "PublishGame",
                                "DeleteGame"));

                // Assert
                // Permissions do not override lock ownership.
                Assert.False(condition: allowed);
        }


        [Theory]
        [InlineData("EditOwnDraft", true, true)]
        [InlineData("EditOwnDraft", false, false)]
        [InlineData("PublishGame", false, true)]
        [InlineData("DeleteGame", false, true)]
        [InlineData("", true, false)]
        public void LockAcquisitionRequiresRelevantPermission(
                string permission,
                bool isOwner,
                bool expected)
        {
                // Arrange
                SortingGameEntity game = CreateGame(
                        owner: OWNER_ID.ToString());

                Guid actorId = isOwner ? OWNER_ID : OTHER_ID;

                // Act
                bool allowed = GameResourceAccessPolicy.CanAccess(
                        game: game,
                        actorId: actorId,
                        operation: GameResourceOperation.AcquireLock,
                        permissions: Permissions(permission));

                // Assert
                Assert.Equal(expected: expected, actual: allowed);
        }


        [Fact]
        public void OwnLockCanBeReleasedAfterPermissionRemoval()
        {
                // Arrange
                SortingGameEntity game = CreateGame(
                        owner: OWNER_ID.ToString());

                game.AcquireLock(
                        holderName: OWNER_ID.ToString(),
                        deviceName: "TestDevice",
                        now: NOW);

                // Act
                bool allowed = GameResourceAccessPolicy.CanAccess(
                        game: game,
                        actorId: OWNER_ID,
                        operation: GameResourceOperation.ReleaseLock,
                        permissions: Permissions());

                // Assert
                Assert.True(condition: allowed);
        }


        [Fact]
        public void LegacyGameIsNotAutomaticallyOwnedByCurrentAccount()
        {
                // Arrange
                SortingGameEntity game = CreateGame(
                        owner: "unknown");

                // Act
                bool allowed = GameResourceAccessPolicy.CanAccess(
                        game: game,
                        actorId: OWNER_ID,
                        operation: GameResourceOperation.Edit,
                        permissions: Permissions("EditOwnDraft"));

                // Assert
                Assert.False(condition: allowed);
        }


        [Fact]
        public void AcquiringNewLockChangesConcurrencyStamp()
        {
                // Arrange
                SortingGameEntity game = CreateGame(
                        owner: OWNER_ID.ToString());

                Guid originalStamp = game.ConcurrencyStamp;

                // Act
                game.AcquireLock(
                        holderName: OWNER_ID.ToString(),
                        deviceName: "TestDevice",
                        now: NOW);

                // Assert
                Assert.NotEqual(
                        expected: originalStamp,
                        actual: game.ConcurrencyStamp);
        }


        [Fact]
        public void ExpiredLockCanBeReplacedByAuthorizedAccount()
        {
                // Arrange
                SortingGameEntity game = CreateGame(
                        owner: OWNER_ID.ToString());

                Guid originalToken = game.AcquireLock(
                        holderName: OWNER_ID.ToString(),
                        deviceName: "OwnerDevice",
                        now: NOW);

                // Act
                bool allowed = GameResourceAccessPolicy.CanAccess(
                        game: game,
                        actorId: OTHER_ID,
                        operation: GameResourceOperation.AcquireLock,
                        permissions: Permissions("EditAnyDraft"));

                Assert.True(condition: allowed);

                Guid replacementToken = game.AcquireLock(
                        holderName: OTHER_ID.ToString(),
                        deviceName: "OtherDevice",
                        now: NOW.AddMinutes(16));

                // Assert
                Assert.NotEqual(
                        expected: originalToken,
                        actual: replacementToken);

                Assert.Equal(
                        expected: OTHER_ID.ToString(),
                        actual: game.EditLock!.HolderName);
        }


        private static SortingGameEntity CreateGame(string owner)
        {
                return SortingGameEntity.Create(
                        title: "Authorization Test Game",
                        actorId: owner,
                        now: NOW);
        }


        private static void PublishGame(SortingGameEntity game)
        {
                Guid token = game.AcquireLock(
                        holderName: OWNER_ID.ToString(),
                        deviceName: "TestDevice",
                        now: NOW);

                CategoryReceiverEntity receiver =
                        game.AddCategoryReceiver(
                                name: "Paper",
                                color: null,
                                imageId: null,
                                lockToken: token,
                                actorId: OWNER_ID.ToString(),
                                now: NOW);

                game.AddCategoryItem(
                        name: "Cardboard",
                        explanation: "",
                        imageId: null,
                        categoryReceiverId: receiver.Id,
                        lockToken: token,
                        actorId: OWNER_ID.ToString(),
                        now: NOW);

                game.Publish(
                        lockToken: token,
                        actorId: OWNER_ID.ToString(),
                        now: NOW);

                game.ReleaseLock(lockToken: token);
        }


        private static IReadOnlySet<string> Permissions(
                params string[] permissions)
        {
                return permissions.ToHashSet(
                        StringComparer.Ordinal);
        }
}

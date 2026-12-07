using EditorService.Domain.Entities;
using EditorService.Domain.Enums;

namespace EditorService.Application.Authorization;

public enum GameResourceOperation
{
        Edit,
        Publish,
        Delete,
        AcquireLock,
        RenewLock,
        ReleaseLock
}

public static class GameResourceAccessPolicy
{
        public static bool CanAccess(
                GameEntity game,
                Guid actorId,
                GameResourceOperation operation,
                IReadOnlySet<string> permissions)
        {
                if (actorId == Guid.Empty)
                {
                        return false;
                }

                bool canEdit = CanEdit(
                        game: game,
                        actorId: actorId,
                        permissions: permissions);

                bool canPublish = permissions.Contains("PublishGame");
                bool canDelete = permissions.Contains("DeleteGame");

                bool canAcquireLock = canEdit || canPublish || canDelete;

                bool ownsLock = OwnsExistingLock(
                        game: game,
                        actorId: actorId);

                return operation switch
                {
                        GameResourceOperation.Edit =>
                                canEdit && ownsLock,

                        GameResourceOperation.Publish =>
                                canPublish && ownsLock,

                        GameResourceOperation.Delete =>
                                canDelete && ownsLock,

                        GameResourceOperation.AcquireLock =>
                                canAcquireLock,

                        GameResourceOperation.RenewLock =>
                                canAcquireLock && ownsLock,

                        GameResourceOperation.ReleaseLock =>
                                ownsLock,

                        _ => false
                };
        }


        private static bool CanEdit(
                GameEntity game,
                Guid actorId,
                IReadOnlySet<string> permissions)
        {
                if (permissions.Contains("EditAnyDraft"))
                {
                        return true;
                }

                // Ownership is based on the immutable account identity.
                return permissions.Contains("EditOwnDraft")
                        && game.Status == GameStatus.Draft
                        && Guid.TryParse(game.CreatedBy, out Guid ownerId)
                        && ownerId == actorId;
        }


        private static bool OwnsExistingLock(
                GameEntity game,
                Guid actorId)
        {
                // Preserve existing domain validation and idempotent release.
                if (game.EditLock is null)
                {
                        return true;
                }

                return Guid.TryParse(
                                game.EditLock.HolderName,
                                out Guid holderId)
                        && holderId == actorId;
        }
}

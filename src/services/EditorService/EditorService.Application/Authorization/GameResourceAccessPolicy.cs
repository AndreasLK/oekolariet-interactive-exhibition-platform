using EditorService.Domain.Entities;
using EditorService.Domain.Enums;

namespace EditorService.Application.Authorization;

// Application operations requiring resource-level authorization.
public enum GameResourceOperation
{
        Edit,
        Publish,
        Delete,
        AcquireLock,
        RenewLock,
        ReleaseLock
}

// Evaluates permissions, game ownership and lock ownership
// independently of HTTP and authentication infrastructure.
public static class GameResourceAccessPolicy
{
        public static bool CanAccess(
                GameEntity game,
                Guid actorId,
                GameResourceOperation operation,
                IReadOnlySet<string> permissions)
        {
                // Reject requests without a valid account identity.
                if (actorId == Guid.Empty)
                {
                        return false;
                }

                bool canEdit = CanEdit(
                        game: game,
                        actorId: actorId,
                        permissions: permissions);

                bool canPublish = permissions.Contains(
                        EditorPermissionNames.PUBLISH_GAME);

                bool canDelete = permissions.Contains(
                        EditorPermissionNames.DELETE_GAME);

                // Editing, publishing and deletion require lock access.
                bool canAcquireLock = canEdit || canPublish || canDelete;

                bool ownsLock = OwnsExistingLock(
                        game: game,
                        actorId: actorId);

                // Combine permissions with resource-specific access rules.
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
                // Unrestricted editors can also maintain legacy games.
                if (permissions.Contains(
                        EditorPermissionNames.EDIT_ANY_DRAFT))
                {
                        return true;
                }

                // Ownership is based on the immutable account identity.
                return permissions.Contains(
                                EditorPermissionNames.EDIT_OWN_DRAFT)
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

                // A permission never grants access to another account's lock.
                return Guid.TryParse(
                                game.EditLock.HolderName,
                                out Guid holderId)
                        && holderId == actorId;
        }
}

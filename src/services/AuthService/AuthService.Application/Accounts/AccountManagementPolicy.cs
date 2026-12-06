using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;

namespace AuthService.Application.Accounts;

public static class AccountManagementPolicy
{
        public static bool CanManageAccount(
                UserAccount actor,
                UserAccount target)
        {
                if (!actor.HasPermission(
                        permission: Permission.ManageAccounts))
                {
                        return false;
                }

                // Inactive accounts retain their potential permissions.
                UserAccount potentialAccount = UserAccount.Restore(
                        id: target.Id,
                        username: target.Username,
                        role: target.Role,
                        isActive: true,
                        permissionOverrides: target.PermissionOverrides);

                if (potentialAccount.HasPermission(
                            permission: Permission.ManageAccounts)
                        || potentialAccount.HasPermission(
                            permission: Permission.ManagePermissions))
                {
                        if (!actor.HasPermission(
                                permission: Permission.ManagePermissions))
                        {
                                return false;
                        }
                }

                // Prevent management of accounts with greater privileges.
                return Enum.GetValues<Permission>()
                        .Where(permission => potentialAccount.HasPermission(
                                permission: permission))
                        .All(permission => actor.HasPermission(
                                permission: permission));
        }
}

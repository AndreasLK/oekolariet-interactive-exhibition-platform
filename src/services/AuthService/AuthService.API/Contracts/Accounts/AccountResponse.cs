using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;

namespace AuthService.API.Contracts.Accounts;

public sealed record PermissionOverrideResponse(
        string Permission,
        bool IsAllowed);

public sealed record AccountResponse(
        Guid Id,
        string Username,
        string Role,
        bool IsActive,
        IReadOnlyList<string> EffectivePermissions,
        IReadOnlyList<PermissionOverrideResponse> PermissionOverrides)
{
        public static AccountResponse FromDomain(UserAccount account)
        {
                // Expose an explicit API contract instead of domain entities.
                return new AccountResponse(
                        Id: account.Id.Value,
                        Username: account.Username.Value,
                        Role: account.Role.ToString(),
                        IsActive: account.IsActive,
                        EffectivePermissions: Enum.GetValues<Permission>()
                                .Where(permission => account.HasPermission(
                                        permission: permission))
                                .Select(permission => permission.ToString())
                                .ToArray(),
                        PermissionOverrides: account.PermissionOverrides
                                .Select(item => new PermissionOverrideResponse(
                                        Permission: item.Permission.ToString(),
                                        IsAllowed: item.IsAllowed))
                                .ToArray());
        }
}

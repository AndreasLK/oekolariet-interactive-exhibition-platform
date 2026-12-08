namespace AuthService.Client.Accounts;

// Browser-facing contracts, independent of domain entities.
public sealed record AccountResponse(
        Guid Id,
        string Username,
        string Role,
        bool IsActive,
        IReadOnlyList<string> EffectivePermissions,
        IReadOnlyList<PermissionOverrideResponse> PermissionOverrides);

public sealed record PermissionOverrideResponse(
        string Permission,
        bool IsAllowed);

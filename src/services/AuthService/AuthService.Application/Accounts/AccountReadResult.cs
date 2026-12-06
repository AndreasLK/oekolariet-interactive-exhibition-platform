namespace AuthService.Application.Accounts;

// Distinguish denied access from an authorized query with no matching account.
public sealed record AccountReadResult<T>(
        bool IsAuthorized,
        T? Value)
        where T : class;

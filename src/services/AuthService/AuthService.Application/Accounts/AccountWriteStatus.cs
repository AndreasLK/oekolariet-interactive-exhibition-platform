namespace AuthService.Application.Accounts;

// Application outcomes remain independent of HTTP status codes.
public enum AccountWriteStatus
{
        Forbidden,
        NotFound,
        ValidationFailed,
        Conflict,
        LastFullyAuthorizedAccount,
        Succeeded
}

using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed record AccountWriteResult(
        AccountWriteStatus Status,
        UserId? AccountId = null,
        IReadOnlyList<string>? ErrorCodes = null);

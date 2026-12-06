using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

// ISP: Account deletion is independent of other persistence operations.
public interface IUserAccountDeleter
{
        public Task<AccountWriteResult> DeleteAsync(
                UserId accountId,
                CancellationToken cancellationToken = default);
}

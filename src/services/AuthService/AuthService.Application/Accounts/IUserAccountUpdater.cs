using AuthService.Domain.Entities;

namespace AuthService.Application.Accounts;

// ISP: Account updates are independent of creation and queries.
public interface IUserAccountUpdater
{
        public Task<AccountWriteResult> UpdateAsync(
                UserAccount account,
                CancellationToken cancellationToken = default);
}

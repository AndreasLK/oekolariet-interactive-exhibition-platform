using AuthService.Domain.Entities;

namespace AuthService.Application.Accounts;

// ISP: Account creation is separated from reading and updating accounts.
public interface IUserAccountCreator
{
        public Task<AccountWriteResult> CreateAsync(
                UserAccount account,
                string password,
                CancellationToken cancellationToken = default);
}

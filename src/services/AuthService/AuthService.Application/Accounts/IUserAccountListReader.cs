using AuthService.Domain.Entities;

namespace AuthService.Application.Accounts;

// ISP: Administrative listing is separate from authentication lookups.
public interface IUserAccountListReader
{
        public Task<IReadOnlyList<UserAccount>> ListAsync(
                CancellationToken cancellationToken = default);
}

using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

// Credential management remains separate from the domain aggregate.
public interface IUserAccountPasswordResetter
{
        public Task<AccountWriteResult> ResetPasswordAsync(
                UserId accountId,
                string newPassword,
                CancellationToken cancellationToken = default);
}

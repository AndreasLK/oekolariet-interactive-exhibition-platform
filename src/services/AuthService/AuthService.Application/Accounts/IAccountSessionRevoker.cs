using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

// Account administration must not depend on session persistence details.
public interface IAccountSessionRevoker
{
        public Task RevokeAllAsync(
                UserId accountId,
                CancellationToken cancellationToken = default);
}

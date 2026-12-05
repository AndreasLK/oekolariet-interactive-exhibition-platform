
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Authentication;

// Read current account state without depending on ASP.NET Identity.
public interface IUserAccountReader
{
        public Task<UserAccount?> FindByIdAsync(
            UserId userId,
            CancellationToken cancellationToken = default);
}

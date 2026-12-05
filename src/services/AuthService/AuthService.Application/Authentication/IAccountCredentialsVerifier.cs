using AuthService.Domain.Entities;

namespace AuthService.Application.Authentication;

// DIP: Application defines the contract.
// Infrastructure will verify credentials using ASP.NET Identity.
public interface IAccountCredentialsVerifier
{
        public Task<UserAccount?> VerifyAsync(
            string username,
            string password,
            CancellationToken cancellationToken = default);
}

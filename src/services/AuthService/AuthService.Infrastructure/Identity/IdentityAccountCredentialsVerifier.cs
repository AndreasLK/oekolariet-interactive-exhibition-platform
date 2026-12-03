
using AuthService.Application.Authentication;
using AuthService.Domain.Entities;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Identity;

public sealed class IdentityAccountCredentialsVerifier
    : IAccountCredentialsVerifier
{
        private readonly UserManager<AuthIdentityUser> _userManager;
        private readonly AuthDbContext _dbContext;

        public IdentityAccountCredentialsVerifier(
            UserManager<AuthIdentityUser> userManager,
            AuthDbContext dbContext)
        {
                ArgumentNullException.ThrowIfNull(userManager);
                ArgumentNullException.ThrowIfNull(dbContext);

                this._userManager = userManager;
                this._dbContext = dbContext;
        }

        public async Task<UserAccount?> VerifyAsync(
            string username,
            string password,
            CancellationToken cancellationToken = default)
        {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(username)
                    || string.IsNullOrWhiteSpace(password))
                {
                        return null;
                }

                // Identity retrieves the account.
                AuthIdentityUser? identityUser =
                    await this._userManager.FindByNameAsync(username);

                if (identityUser is null)
                {
                        return null;
                }

                cancellationToken.ThrowIfCancellationRequested();

                // Identity verifies the stored password hash.
                bool validPassword =
                    await this._userManager.CheckPasswordAsync(
                        identityUser,
                        password);

                cancellationToken.ThrowIfCancellationRequested();

                if (!validPassword)
                {
                        return null;
                }

                // Explicit Loading: Retrieve individual permissions after authentication.
                await this._dbContext.Entry(identityUser)
                    .Collection(user => user.PermissionOverrides)
                    .LoadAsync(cancellationToken);

                // Map the complete Identity account to the Domain entity.
                return AuthAccountMapper.ToDomain(identityUser);
        }
}

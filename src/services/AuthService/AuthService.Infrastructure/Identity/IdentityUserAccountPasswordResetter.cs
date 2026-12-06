using AuthService.Application.Accounts;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Identity;

public sealed class IdentityUserAccountPasswordResetter
        : IUserAccountPasswordResetter
{
        private readonly AuthDbContext _dbContext;
        private readonly UserManager<AuthIdentityUser> _userManager;

        public IdentityUserAccountPasswordResetter(
                AuthDbContext dbContext,
                UserManager<AuthIdentityUser> userManager)
        {
                this._dbContext = dbContext;
                this._userManager = userManager;
        }


        public async Task<AccountWriteResult> ResetPasswordAsync(
                UserId accountId,
                string newPassword,
                CancellationToken cancellationToken = default)
        {
                // Both credential changes must succeed atomically.
                if (this._dbContext.Database.CurrentTransaction is null)
                {
                        throw new InvalidOperationException(
                                message: "Password reset requires a transaction.");
                }

                AuthIdentityUser? identityUser =
                        await this._dbContext.Users.SingleOrDefaultAsync(
                                predicate: user => user.Id == accountId.Value,
                                cancellationToken: cancellationToken);

                if (identityUser is null)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.NotFound);
                }

                if (await this._userManager.HasPasswordAsync(
                        user: identityUser))
                {
                        IdentityResult removalResult =
                                await this._userManager.RemovePasswordAsync(
                                        user: identityUser);

                        if (!removalResult.Succeeded)
                        {
                                return MapFailure(removalResult);
                        }
                }

                cancellationToken.ThrowIfCancellationRequested();

                // Identity validates and hashes the replacement password.
                IdentityResult result =
                        await this._userManager.AddPasswordAsync(
                                user: identityUser,
                                password: newPassword);

                cancellationToken.ThrowIfCancellationRequested();

                if (result.Succeeded)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Succeeded,
                                AccountId: accountId);
                }

                // The enclosing transaction restores the original credentials.
                return MapFailure(result);
        }


        private static AccountWriteResult MapFailure(
                IdentityResult result)
        {
                string[] errorCodes = result.Errors
                        .Select(error => error.Code)
                        .ToArray();

                AccountWriteStatus status =
                        errorCodes.Contains("ConcurrencyFailure")
                                ? AccountWriteStatus.Conflict
                                : AccountWriteStatus.ValidationFailed;

                return new AccountWriteResult(
                        Status: status,
                        ErrorCodes: errorCodes);
        }
}

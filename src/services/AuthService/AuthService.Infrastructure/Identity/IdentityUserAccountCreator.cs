using AuthService.Application.Accounts;
using AuthService.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Infrastructure.Identity;

public sealed class IdentityUserAccountCreator : IUserAccountCreator
{
        private readonly UserManager<AuthIdentityUser> _userManager;

        public IdentityUserAccountCreator(
                UserManager<AuthIdentityUser> userManager)
        {
                this._userManager = userManager;
        }

        public async Task<AccountWriteResult> CreateAsync(
                UserAccount account,
                string password,
                CancellationToken cancellationToken = default)
        {
                cancellationToken.ThrowIfCancellationRequested();

                AuthIdentityUser identityUser = new()
                {
                        Id = account.Id.Value,
                        UserName = account.Username.Value,
                        Role = account.Role,
                        IsActive = account.IsActive,
                        PermissionOverrides = account.PermissionOverrides
                                .Select(item => new AuthPermissionOverride
                                {
                                        UserId = account.Id.Value,
                                        Permission = item.Permission,
                                        IsAllowed = item.IsAllowed
                                })
                                .ToList()
                };

                // Identity validates credentials and hashes the password.
                IdentityResult result = await this._userManager.CreateAsync(
                        user: identityUser,
                        password: password);

                cancellationToken.ThrowIfCancellationRequested();

                if (result.Succeeded)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Succeeded,
                                AccountId: account.Id);
                }

                return MapFailure(result);
        }


        private static AccountWriteResult MapFailure(
                IdentityResult result)
        {
                string[] errorCodes = result.Errors
                        .Select(error => error.Code)
                        .ToArray();

                // Duplicate usernames represent a persistence conflict.
                AccountWriteStatus status =
                        errorCodes.Contains("DuplicateUserName")
                                ? AccountWriteStatus.Conflict
                                : AccountWriteStatus.ValidationFailed;

                return new AccountWriteResult(
                        Status: status,
                        ErrorCodes: errorCodes);
        }
}

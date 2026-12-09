using AuthService.Application.Accounts;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Identity;

public sealed class IdentityUserAccountUpdater : IUserAccountUpdater
{
        private readonly AuthDbContext _dbContext;
        private readonly UserManager<AuthIdentityUser> _userManager;

        public IdentityUserAccountUpdater(
                AuthDbContext dbContext,
                UserManager<AuthIdentityUser> userManager)
        {
                this._dbContext = dbContext;
                this._userManager = userManager;
        }


        public async Task<AccountWriteResult> UpdateAsync(
                UserAccount account,
                CancellationToken cancellationToken = default)
        {
                AuthIdentityUser? identityUser =
                        await this._dbContext.Users
                                .Include(user => user.PermissionOverrides)
                                .SingleOrDefaultAsync(
                                        predicate: user => user.Id == account.Id.Value,
                                        cancellationToken: cancellationToken);

                if (identityUser is null)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.NotFound);
                }

                // Map the approved domain state onto the tracked entity.
                identityUser.UserName = account.Username.Value;
                identityUser.Role = account.Role;
                identityUser.IsActive = account.IsActive;

                this.SynchronizePermissionOverrides(
                        identityUser: identityUser,
                        account: account);

                // Identity handles username validation and normalization.
                IdentityResult result = await this._userManager.UpdateAsync(
                        user: identityUser);

                cancellationToken.ThrowIfCancellationRequested();

                if (result.Succeeded)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Succeeded,
                                AccountId: account.Id);
                }

                return MapFailure(result);
        }


        private void SynchronizePermissionOverrides(
                AuthIdentityUser identityUser,
                UserAccount account)
        {
                Dictionary<Permission, bool> desiredOverrides =
                        account.PermissionOverrides.ToDictionary(
                                keySelector: item => item.Permission,
                                elementSelector: item => item.IsAllowed);

                foreach (AuthPermissionOverride existing
                        in identityUser.PermissionOverrides.ToList())
                {
                        if (desiredOverrides.Remove(
                                key: existing.Permission,
                                value: out bool isAllowed))
                        {
                                existing.IsAllowed = isAllowed;
                        }
                        else
                        {
                                // Remove overrides absent from the domain state.
                                identityUser.PermissionOverrides.Remove(existing);

                                this._dbContext
                                        .Set<AuthPermissionOverride>()
                                        .Remove(existing);
                        }
                }

                // Remaining entries represent new permission overrides.
                foreach (var desired in desiredOverrides)
                {
                        AuthPermissionOverride permissionOverride = new()
                        {
                                UserId = identityUser.Id,
                                Permission = desired.Key,
                                IsAllowed = desired.Value
                        };

                        identityUser.PermissionOverrides.Add(
                                permissionOverride);

                        this._dbContext
                                .Set<AuthPermissionOverride>()
                                .Add(permissionOverride);
                }
        }


        private static AccountWriteResult MapFailure(
                IdentityResult result)
        {
                string[] errorCodes = result.Errors
                        .Select(error => error.Code)
                        .ToArray();

                AccountWriteStatus status =
                        errorCodes.Contains("DuplicateUserName")
                        || errorCodes.Contains("ConcurrencyFailure")
                                ? AccountWriteStatus.Conflict
                                : AccountWriteStatus.ValidationFailed;

                return new AccountWriteResult(
                        Status: status,
                        ErrorCodes: errorCodes);
        }
}

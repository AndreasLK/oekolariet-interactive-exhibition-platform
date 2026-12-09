using AuthService.Application.Accounts;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Identity;

public sealed class IdentityUserAccountDeleter : IUserAccountDeleter
{
        private const string SESSION_HISTORY_EXISTS =
                "SessionHistoryExists";

        private readonly AuthDbContext _dbContext;
        private readonly UserManager<AuthIdentityUser> _userManager;

        public IdentityUserAccountDeleter(
                AuthDbContext dbContext,
                UserManager<AuthIdentityUser> userManager)
        {
                this._dbContext = dbContext;
                this._userManager = userManager;
        }


        public async Task<AccountWriteResult> DeleteAsync(
                UserId accountId,
                CancellationToken cancellationToken = default)
        {
                AuthIdentityUser? identityUser =
                        await this._dbContext.Users.SingleOrDefaultAsync(
                                predicate: user => user.Id == accountId.Value,
                                cancellationToken: cancellationToken);

                if (identityUser is null)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.NotFound);
                }

                bool hasSessionHistory =
                        await this._dbContext.AuthSessions.AnyAsync(
                                predicate: session =>
                                        session.UserId == accountId.Value,
                                cancellationToken: cancellationToken);

                // Preserve session history and referential integrity.
                if (hasSessionHistory)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Conflict,
                                ErrorCodes: [SESSION_HISTORY_EXISTS]);
                }

                IdentityResult result = await this._userManager.DeleteAsync(
                        user: identityUser);

                cancellationToken.ThrowIfCancellationRequested();

                if (result.Succeeded)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Succeeded,
                                AccountId: accountId);
                }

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

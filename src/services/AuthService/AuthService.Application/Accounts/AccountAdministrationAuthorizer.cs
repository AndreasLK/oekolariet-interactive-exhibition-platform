using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class AccountAdministrationAuthorizer
{
        private readonly IUserAccountReader _accountReader;

        public AccountAdministrationAuthorizer(
                IUserAccountReader accountReader)
        {
                this._accountReader = accountReader;
        }

        public async Task<bool> HasPermissionAsync(
                UserId actorId,
                Permission permission,
                CancellationToken cancellationToken = default)
        {
                // Evaluate current permissions instead of stale JWT claims.
                UserAccount? actor = await this._accountReader.FindByIdAsync(
                        userId: actorId,
                        cancellationToken: cancellationToken);

                // Fail closed when the caller's account no longer exists.
                return actor is not null
                        && actor.HasPermission(permission: permission);
        }
}

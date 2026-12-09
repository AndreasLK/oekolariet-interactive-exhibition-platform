using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class GetAccountUseCase
{
        private readonly AccountAdministrationAuthorizer _authorizer;
        private readonly IUserAccountReader _accountReader;

        public GetAccountUseCase(
                AccountAdministrationAuthorizer authorizer,
                IUserAccountReader accountReader)
        {
                this._authorizer = authorizer;
                this._accountReader = accountReader;
        }

        public async Task<AccountReadResult<UserAccount>> ExecuteAsync(
                UserId actorId,
                UserId targetId,
                CancellationToken cancellationToken = default)
        {
                bool isAuthorized = await this._authorizer.HasPermissionAsync(
                        actorId: actorId,
                        permission: Permission.ManageAccounts,
                        cancellationToken: cancellationToken);

                // Do not reveal whether the target exists to unauthorized callers.
                if (!isAuthorized)
                {
                        return new(
                                IsAuthorized: false,
                                Value: null);
                }

                UserAccount? account = await this._accountReader.FindByIdAsync(
                        userId: targetId,
                        cancellationToken: cancellationToken);

                return new(
                        IsAuthorized: true,
                        Value: account);
        }
}

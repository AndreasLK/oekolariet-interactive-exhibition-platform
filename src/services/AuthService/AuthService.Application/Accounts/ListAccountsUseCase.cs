using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class ListAccountsUseCase
{
        private readonly AccountAdministrationAuthorizer _authorizer;
        private readonly IUserAccountListReader _accountListReader;

        public ListAccountsUseCase(
                AccountAdministrationAuthorizer authorizer,
                IUserAccountListReader accountListReader)
        {
                this._authorizer = authorizer;
                this._accountListReader = accountListReader;
        }

        public async Task<AccountReadResult<IReadOnlyList<UserAccount>>> ExecuteAsync(
                UserId actorId,
                CancellationToken cancellationToken = default)
        {
                // Authorization must succeed before accessing account data.
                bool isAuthorized = await this._authorizer.HasPermissionAsync(
                        actorId: actorId,
                        permission: Permission.ManageAccounts,
                        cancellationToken: cancellationToken);

                if (!isAuthorized)
                {
                        return new(
                                IsAuthorized: false,
                                Value: null);
                }

                IReadOnlyList<UserAccount> accounts =
                        await this._accountListReader.ListAsync(
                                cancellationToken: cancellationToken);

                return new(
                        IsAuthorized: true,
                        Value: accounts);
        }
}

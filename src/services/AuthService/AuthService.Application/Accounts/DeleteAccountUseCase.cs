using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class DeleteAccountUseCase
{
        private readonly IUserAccountReader _accountReader;
        private readonly IUserAccountDeleter _accountDeleter;
        private readonly IAccountAdministrationTransaction _transaction;
        private readonly LastFullyAuthorizedAccountGuard _guard;

        public DeleteAccountUseCase(
                IUserAccountReader accountReader,
                IUserAccountDeleter accountDeleter,
                IAccountAdministrationTransaction transaction,
                LastFullyAuthorizedAccountGuard guard)
        {
                this._accountReader = accountReader;
                this._accountDeleter = accountDeleter;
                this._transaction = transaction;
                this._guard = guard;
        }


        public Task<AccountWriteResult> ExecuteAsync(
                UserId actorId,
                UserId targetId,
                CancellationToken cancellationToken = default)
        {
                // Authorization and deletion share one transaction boundary.
                return this._transaction.ExecuteAsync(
                        operation: token => this.DeleteAsync(
                                actorId: actorId,
                                targetId: targetId,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> DeleteAsync(
                UserId actorId,
                UserId targetId,
                CancellationToken cancellationToken)
        {
                UserAccount? actor = await this._accountReader.FindByIdAsync(
                        userId: actorId,
                        cancellationToken: cancellationToken);

                if (actor is null || !actor.HasPermission(
                        permission: Permission.ManageAccounts))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                UserAccount? target = await this._accountReader.FindByIdAsync(
                        userId: targetId,
                        cancellationToken: cancellationToken);

                if (target is null)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.NotFound);
                }

                // Prevent deletion of accounts with greater privileges.
                if (!AccountManagementPolicy.CanManageAccount(
                        actor: actor,
                        target: target))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                // Preserve at least one fully authorized active account.
                if (!await this._guard.CanDeleteAsync(
                        targetId: targetId,
                        cancellationToken: cancellationToken))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.LastFullyAuthorizedAccount);
                }

                return await this._accountDeleter.DeleteAsync(
                        accountId: targetId,
                        cancellationToken: cancellationToken);
        }
}

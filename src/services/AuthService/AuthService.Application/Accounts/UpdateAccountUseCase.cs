using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class UpdateAccountUseCase
{
        private readonly IUserAccountReader _accountReader;
        private readonly IUserAccountUpdater _accountUpdater;
        private readonly IAccountAdministrationTransaction _transaction;
        private readonly LastFullyAuthorizedAccountGuard _guard;
        private readonly IAccountSessionRevoker _sessionRevoker;

        public UpdateAccountUseCase(
                IUserAccountReader accountReader,
                IUserAccountUpdater accountUpdater,
                IAccountAdministrationTransaction transaction,
                LastFullyAuthorizedAccountGuard guard,
                IAccountSessionRevoker sessionRevoker)
        {
                this._accountReader = accountReader;
                this._accountUpdater = accountUpdater;
                this._transaction = transaction;
                this._guard = guard;
                this._sessionRevoker = sessionRevoker;
        }


        public Task<AccountWriteResult> ExecuteAsync(
                UserId actorId,
                UserId targetId,
                string username,
                RoleProfile role,
                bool isActive,
                CancellationToken cancellationToken = default)
        {
                return this._transaction.ExecuteAsync(
                        operation: token => this.UpdateAsync(
                                actorId: actorId,
                                targetId: targetId,
                                username: username,
                                role: role,
                                isActive: isActive,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> UpdateAsync(
                UserId actorId,
                UserId targetId,
                string username,
                RoleProfile role,
                bool isActive,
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

                if (string.IsNullOrWhiteSpace(value: username)
                        || !Enum.IsDefined(value: role))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.ValidationFailed);
                }

                UserAccount? target = await this._accountReader.FindByIdAsync(
                        userId: targetId,
                        cancellationToken: cancellationToken);

                if (target is null)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.NotFound);
                }

                return await this.ApplyUpdateAsync(
                        actor: actor,
                        target: target,
                        username: username,
                        role: role,
                        isActive: isActive,
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> ApplyUpdateAsync(
                UserAccount actor,
                UserAccount target,
                string username,
                RoleProfile role,
                bool isActive,
                CancellationToken cancellationToken)
        {
                if (!AccountManagementPolicy.CanManageAccount(
                        actor: actor,
                        target: target))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                bool roleChanged = target.Role != role;
                bool statusChanged = target.IsActive != isActive;

                if (roleChanged && !actor.HasPermission(
                        permission: Permission.ManagePermissions))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                UserAccount proposedAccount = CreateProposedAccount(
                        target: target,
                        username: username,
                        role: role,
                        isActive: isActive);

                // Validate both the original and proposed permission profiles.
                if (!AccountManagementPolicy.CanManageAccount(
                        actor: actor,
                        target: proposedAccount))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                if (!await this._guard.CanUpdateAsync(
                        proposedAccount: proposedAccount,
                        cancellationToken: cancellationToken))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.LastFullyAuthorizedAccount);
                }

                return await this.PersistUpdateAsync(
                        account: proposedAccount,
                        revokeSessions: roleChanged || statusChanged,
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> PersistUpdateAsync(
                UserAccount account,
                bool revokeSessions,
                CancellationToken cancellationToken)
        {
                AccountWriteResult result =
                        await this._accountUpdater.UpdateAsync(
                                account: account,
                                cancellationToken: cancellationToken);

                if (result.Status == AccountWriteStatus.Succeeded
                        && revokeSessions)
                {
                        // Account changes and session revocation are atomic.
                        await this._sessionRevoker.RevokeAllAsync(
                                accountId: account.Id,
                                cancellationToken: cancellationToken);
                }

                return result;
        }


        private static UserAccount CreateProposedAccount(
                UserAccount target,
                string username,
                RoleProfile role,
                bool isActive)
        {
                // Preserve the original aggregate until validation succeeds.
                UserAccount account = UserAccount.Restore(
                        id: target.Id,
                        username: target.Username,
                        role: target.Role,
                        isActive: target.IsActive,
                        permissionOverrides: target.PermissionOverrides);

                account.Rename(
                        username: Username.Create(value: username));

                account.ChangeRole(role: role);

                if (isActive)
                {
                        account.Activate();
                }
                else
                {
                        account.Deactivate();
                }

                return account;
        }
}

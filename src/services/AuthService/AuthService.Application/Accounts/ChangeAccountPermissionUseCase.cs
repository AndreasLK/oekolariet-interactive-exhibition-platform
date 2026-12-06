using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class ChangeAccountPermissionUseCase
{
        private readonly IUserAccountReader _accountReader;
        private readonly IUserAccountUpdater _accountUpdater;
        private readonly IAccountAdministrationTransaction _transaction;
        private readonly LastFullyAuthorizedAccountGuard _guard;
        private readonly IAccountSessionRevoker _sessionRevoker;

        public ChangeAccountPermissionUseCase(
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
                Permission permission,
                bool? isAllowed,
                CancellationToken cancellationToken = default)
        {
                return this._transaction.ExecuteAsync(
                        operation: token => this.ChangePermissionAsync(
                                actorId: actorId,
                                targetId: targetId,
                                permission: permission,
                                isAllowed: isAllowed,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> ChangePermissionAsync(
                UserId actorId,
                UserId targetId,
                Permission permission,
                bool? isAllowed,
                CancellationToken cancellationToken)
        {
                UserAccount? actor = await this._accountReader.FindByIdAsync(
                        userId: actorId,
                        cancellationToken: cancellationToken);

                // Permission administration requires both management permissions.
                if (actor is null
                        || !actor.HasPermission(permission: Permission.ManageAccounts)
                        || !actor.HasPermission(permission: Permission.ManagePermissions))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                if (!Enum.IsDefined(value: permission))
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

                return await this.ApplyPermissionAsync(
                        actor: actor,
                        target: target,
                        permission: permission,
                        isAllowed: isAllowed,
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> ApplyPermissionAsync(
                UserAccount actor,
                UserAccount target,
                Permission permission,
                bool? isAllowed,
                CancellationToken cancellationToken)
        {
                if (!AccountManagementPolicy.CanManageAccount(
                        actor: actor,
                        target: target))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                // Administrator permissions are fixed by the domain.
                if (target.Role == RoleProfile.Administrator)
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.ValidationFailed);
                }

                UserAccount proposedAccount = CreateProposedAccount(
                        target: target,
                        permission: permission,
                        isAllowed: isAllowed);

                // Resetting an override may also grant additional permissions.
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

                return await this.PersistChangeAsync(
                        account: proposedAccount,
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> PersistChangeAsync(
                UserAccount account,
                CancellationToken cancellationToken)
        {
                AccountWriteResult result =
                        await this._accountUpdater.UpdateAsync(
                                account: account,
                                cancellationToken: cancellationToken);

                if (result.Status == AccountWriteStatus.Succeeded)
                {
                        // Require new authentication after permission changes.
                        await this._sessionRevoker.RevokeAllAsync(
                                accountId: account.Id,
                                cancellationToken: cancellationToken);
                }

                return result;
        }


        private static UserAccount CreateProposedAccount(
                UserAccount target,
                Permission permission,
                bool? isAllowed)
        {
                UserAccount account = UserAccount.Restore(
                        id: target.Id,
                        username: target.Username,
                        role: target.Role,
                        isActive: target.IsActive,
                        permissionOverrides: target.PermissionOverrides);

                if (isAllowed.HasValue)
                {
                        account.SetPermissionOverride(
                                permission: permission,
                                isAllowed: isAllowed.Value);
                }
                else
                {
                        account.ResetPermissionOverride(
                                permission: permission);
                }

                return account;
        }
}

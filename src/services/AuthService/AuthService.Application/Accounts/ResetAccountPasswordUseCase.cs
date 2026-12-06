using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

public sealed class ResetAccountPasswordUseCase
{
        private readonly IUserAccountReader _accountReader;
        private readonly IUserAccountPasswordResetter _passwordResetter;
        private readonly IAccountAdministrationTransaction _transaction;
        private readonly IAccountSessionRevoker _sessionRevoker;

        public ResetAccountPasswordUseCase(
                IUserAccountReader accountReader,
                IUserAccountPasswordResetter passwordResetter,
                IAccountAdministrationTransaction transaction,
                IAccountSessionRevoker sessionRevoker)
        {
                this._accountReader = accountReader;
                this._passwordResetter = passwordResetter;
                this._transaction = transaction;
                this._sessionRevoker = sessionRevoker;
        }


        public Task<AccountWriteResult> ExecuteAsync(
                UserId actorId,
                UserId targetId,
                string newPassword,
                CancellationToken cancellationToken = default)
        {
                // Credential changes and session revocation are atomic.
                return this._transaction.ExecuteAsync(
                        operation: token => this.ResetPasswordAsync(
                                actorId: actorId,
                                targetId: targetId,
                                newPassword: newPassword,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> ResetPasswordAsync(
                UserId actorId,
                UserId targetId,
                string newPassword,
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

                if (string.IsNullOrWhiteSpace(value: newPassword))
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

                // Prevent account takeover through administrative password reset.
                if (!AccountManagementPolicy.CanManageAccount(
                        actor: actor,
                        target: target))
                {
                        return new AccountWriteResult(
                                Status: AccountWriteStatus.Forbidden);
                }

                return await this.PersistPasswordAsync(
                        accountId: target.Id,
                        newPassword: newPassword,
                        cancellationToken: cancellationToken);
        }


        private async Task<AccountWriteResult> PersistPasswordAsync(
                UserId accountId,
                string newPassword,
                CancellationToken cancellationToken)
        {
                AccountWriteResult result =
                        await this._passwordResetter.ResetPasswordAsync(
                                accountId: accountId,
                                newPassword: newPassword,
                                cancellationToken: cancellationToken);

                if (result.Status == AccountWriteStatus.Succeeded)
                {
                        // Require authentication with the replacement password.
                        await this._sessionRevoker.RevokeAllAsync(
                                accountId: accountId,
                                cancellationToken: cancellationToken);
                }

                return result;
        }
}

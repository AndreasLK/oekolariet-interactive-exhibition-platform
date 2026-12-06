using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Accounts;

// Cross-aggregate invariants require access to multiple accounts.
public sealed class LastFullyAuthorizedAccountGuard
{
        private readonly IUserAccountListReader _accountListReader;

        public LastFullyAuthorizedAccountGuard(
                IUserAccountListReader accountListReader)
        {
                this._accountListReader = accountListReader;
        }


        public async Task<bool> CanUpdateAsync(
                UserAccount proposedAccount,
                CancellationToken cancellationToken = default)
        {
                // The proposed state already satisfies the invariant.
                if (proposedAccount.IsFullyAuthorized())
                {
                        return true;
                }

                return await this.HasOtherFullyAuthorizedAccountAsync(
                        excludedAccountId: proposedAccount.Id,
                        cancellationToken: cancellationToken);
        }


        public Task<bool> CanDeleteAsync(
                UserId targetId,
                CancellationToken cancellationToken = default)
        {
                return this.HasOtherFullyAuthorizedAccountAsync(
                        excludedAccountId: targetId,
                        cancellationToken: cancellationToken);
        }


        private async Task<bool> HasOtherFullyAuthorizedAccountAsync(
                UserId excludedAccountId,
                CancellationToken cancellationToken)
        {
                IReadOnlyList<UserAccount> accounts =
                        await this._accountListReader.ListAsync(
                                cancellationToken: cancellationToken);

                // Exclude the target's previously persisted state.
                return accounts.Any(account =>
                        account.Id != excludedAccountId
                        && account.IsFullyAuthorized());
        }
}

using AuthService.Application.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace AuthService.Infrastructure.Persistence.Transactions;

public sealed class AccountAdministrationTransaction
        : IAccountAdministrationTransaction
{
        private readonly AuthDbContext _dbContext;

        public AccountAdministrationTransaction(
                AuthDbContext dbContext)
        {
                this._dbContext = dbContext;
        }

        public async Task<AccountWriteResult> ExecuteAsync(
                Func<CancellationToken, Task<AccountWriteResult>> operation,
                CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(argument: operation);

                // SQLite acquires the write reservation before authorization
                // and cross-aggregate invariant checks.
                await using IDbContextTransaction transaction =
                        await this._dbContext.Database.BeginTransactionAsync(
                                isolationLevel: IsolationLevel.Serializable,
                                cancellationToken: cancellationToken);

                try
                {
                        AccountWriteResult result =
                                await operation(cancellationToken);

                        if (result.Status != AccountWriteStatus.Succeeded)
                        {
                                await transaction.RollbackAsync(
                                        cancellationToken: CancellationToken.None);

                                return result;
                        }

                        await this._dbContext.SaveChangesAsync(
                                cancellationToken: cancellationToken);

                        await transaction.CommitAsync(
                                cancellationToken: cancellationToken);

                        return result;
                }
                finally
                {
                        // Disposal rolls back uncommitted transactions.
                        // Clear tracked state to prevent accidental reuse.
                        this._dbContext.ChangeTracker.Clear();
                }
        }
}

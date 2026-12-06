using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace AuthService.Infrastructure.Persistence.Transactions;

public sealed class AccountAdministrationTransaction
        : IAccountAdministrationTransaction, ILoginTransaction
{
        private readonly AuthDbContext _dbContext;

        public AccountAdministrationTransaction(
                AuthDbContext dbContext)
        {
                this._dbContext = dbContext;
        }


        public Task<AccountWriteResult> ExecuteAsync(
                Func<CancellationToken, Task<AccountWriteResult>> operation,
                CancellationToken cancellationToken = default)
        {
                return this.ExecuteCoreAsync(
                        operation: operation,
                        shouldCommit: result =>
                                result.Status == AccountWriteStatus.Succeeded,
                        cancellationToken: cancellationToken);
        }


        public Task<LoginResult?> ExecuteLoginAsync(
                Func<CancellationToken, Task<LoginResult?>> operation,
                CancellationToken cancellationToken = default)
        {
                return this.ExecuteCoreAsync(
                        operation: operation,
                        shouldCommit: result => result is not null,
                        cancellationToken: cancellationToken);
        }


        private async Task<T> ExecuteCoreAsync<T>(
                Func<CancellationToken, Task<T>> operation,
                Func<T, bool> shouldCommit,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: operation);

                // Reserve SQLite write access before reading account state.
                await using IDbContextTransaction transaction =
                        await this._dbContext.Database.BeginTransactionAsync(
                                isolationLevel: IsolationLevel.Serializable,
                                cancellationToken: cancellationToken);

                try
                {
                        T result = await operation(cancellationToken);

                        if (!shouldCommit(result))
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
                        this._dbContext.ChangeTracker.Clear();
                }
        }
}

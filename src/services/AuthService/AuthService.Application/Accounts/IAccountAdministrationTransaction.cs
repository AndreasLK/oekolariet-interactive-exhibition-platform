namespace AuthService.Application.Accounts;

// DIP: Application defines the transaction boundary.
// Infrastructure provides atomic persistence.
public interface IAccountAdministrationTransaction
{
        // Commit only successful operations.
        // Roll back rejected operations and exceptions.
        public Task<AccountWriteResult> ExecuteAsync(
                Func<CancellationToken, Task<AccountWriteResult>> operation,
                CancellationToken cancellationToken = default);
}

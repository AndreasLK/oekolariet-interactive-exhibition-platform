namespace AuthService.Application.Authentication;

// Credential verification and session creation share one transaction.
public interface ILoginTransaction
{
        public Task<LoginResult?> ExecuteLoginAsync(
                Func<CancellationToken, Task<LoginResult?>> operation,
                CancellationToken cancellationToken = default);
}

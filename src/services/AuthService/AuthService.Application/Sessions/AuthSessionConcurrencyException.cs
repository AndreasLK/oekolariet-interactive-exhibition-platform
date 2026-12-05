namespace AuthService.Application.Sessions;

// DIP: Expose concurrency conflicts without depending on EF Core.
public sealed class AuthSessionConcurrencyException : Exception
{
        public AuthSessionConcurrencyException(
                string message,
                Exception? innerException = null)
                : base(
                        message: message,
                        innerException: innerException)
        {
        }
}

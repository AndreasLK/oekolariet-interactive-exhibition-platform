namespace AuthService.Application.Authentication;

public sealed record RefreshResult(
        IssuedAccessToken AccessToken,
        string RefreshToken,
        DateTimeOffset SessionExpiresAtUtc)
{
        // Prevent accidental exposure of credentials in logs.
        public override string ToString()
        {
                return "[REDACTED]";
        }
}

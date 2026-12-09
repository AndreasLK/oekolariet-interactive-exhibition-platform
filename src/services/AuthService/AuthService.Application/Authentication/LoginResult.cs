namespace AuthService.Application.Authentication;

// Represents the credentials and expiration returned by login.
public sealed record LoginResult(
    IssuedAccessToken AccessToken,
    string RefreshToken,
    DateTimeOffset SessionExpiresAtUtc);

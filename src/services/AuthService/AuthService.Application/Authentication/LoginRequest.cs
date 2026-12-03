namespace AuthService.Application.Authentication;

// Application input, independent of HTTP and Infrastructure.
public sealed record LoginRequest(
    string Username,
    string Password);

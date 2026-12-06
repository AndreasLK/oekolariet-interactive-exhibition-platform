
namespace AuthService.Application.Authentication;

// Application settings for session lifetime.
// Values will be supplied by the API configuration.
public sealed record LoginSessionSettings(
    TimeSpan IdleTimeout,
    TimeSpan AbsoluteTimeout);

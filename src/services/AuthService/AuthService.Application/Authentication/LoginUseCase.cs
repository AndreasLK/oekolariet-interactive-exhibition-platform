
using AuthService.Application.Sessions;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Authentication;

public sealed class LoginUseCase
{
        private readonly IAccountCredentialsVerifier _credentialsVerifier;
        private readonly IAuthSessionRepository _sessionRepository;
        private readonly IRefreshTokenService _refreshTokenService;
        private readonly IAccessTokenIssuer _accessTokenIssuer;
        private readonly TimeProvider _timeProvider;
        private readonly LoginSessionSettings _settings;

        public LoginUseCase(
            IAccountCredentialsVerifier credentialsVerifier,
            IAuthSessionRepository sessionRepository,
            IRefreshTokenService refreshTokenService,
            IAccessTokenIssuer accessTokenIssuer,
            TimeProvider timeProvider,
            LoginSessionSettings settings)
        {
                ArgumentNullException.ThrowIfNull(credentialsVerifier);
                ArgumentNullException.ThrowIfNull(sessionRepository);
                ArgumentNullException.ThrowIfNull(refreshTokenService);
                ArgumentNullException.ThrowIfNull(accessTokenIssuer);
                ArgumentNullException.ThrowIfNull(timeProvider);
                ArgumentNullException.ThrowIfNull(settings);

                // DIP: Dependencies are injected, not created here.
                this._credentialsVerifier = credentialsVerifier;
                this._sessionRepository = sessionRepository;
                this._refreshTokenService = refreshTokenService;
                this._accessTokenIssuer = accessTokenIssuer;
                this._timeProvider = timeProvider;
                this._settings = settings;
        }


        public async Task<LoginResult?> ExecuteAsync(
            LoginRequest request,
            CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(request);

                UserAccount? account = await this._credentialsVerifier.VerifyAsync(
                    username: request.Username,
                    password: request.Password,
                    cancellationToken: cancellationToken);

                // Reject invalid credentials and inactive accounts.
                if (account is null || !account.IsActive)
                {
                        return null;
                }

                DateTimeOffset nowUtc = this._timeProvider.GetUtcNow();

                // Domain controls session lifetime and expiration rules.
                AuthSession session = AuthSession.Create(
                    id: AuthSessionId.CreateNew(),
                    userId: account.Id,
                    nowUtc: nowUtc,
                    idleTimeout: this._settings.IdleTimeout,
                    absoluteTimeout: this._settings.AbsoluteTimeout);

                // Generate a secure refresh token and persist only its hash.
                IssuedRefreshToken refreshToken =
                    this._refreshTokenService.Generate();

                session.RegisterInitialRefreshToken(
                    tokenHash: refreshToken.Hash,
                    nowUtc: nowUtc);

                // Issue the short-lived access token.
                IssuedAccessToken accessToken =
                    this._accessTokenIssuer.Issue(account);

                // The session must be persisted before credentials are returned.
                await this._sessionRepository.AddAsync(
                    session: session,
                    cancellationToken: cancellationToken);

                return new LoginResult(
                    AccessToken: accessToken,
                    RefreshToken: refreshToken.Value,
                    SessionExpiresAtUtc: session.AbsoluteExpiresAtUtc);
        }

}

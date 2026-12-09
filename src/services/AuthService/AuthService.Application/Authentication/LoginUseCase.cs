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
        private readonly ILoginTransaction _transaction;

        public LoginUseCase(
                IAccountCredentialsVerifier credentialsVerifier,
                IAuthSessionRepository sessionRepository,
                IRefreshTokenService refreshTokenService,
                IAccessTokenIssuer accessTokenIssuer,
                TimeProvider timeProvider,
                LoginSessionSettings settings,
                ILoginTransaction transaction)
        {
                ArgumentNullException.ThrowIfNull(credentialsVerifier);
                ArgumentNullException.ThrowIfNull(sessionRepository);
                ArgumentNullException.ThrowIfNull(refreshTokenService);
                ArgumentNullException.ThrowIfNull(accessTokenIssuer);
                ArgumentNullException.ThrowIfNull(timeProvider);
                ArgumentNullException.ThrowIfNull(settings);
                ArgumentNullException.ThrowIfNull(transaction);

                this._credentialsVerifier = credentialsVerifier;
                this._sessionRepository = sessionRepository;
                this._refreshTokenService = refreshTokenService;
                this._accessTokenIssuer = accessTokenIssuer;
                this._timeProvider = timeProvider;
                this._settings = settings;
                this._transaction = transaction;
        }


        public Task<LoginResult?> ExecuteAsync(
                LoginRequest request,
                CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(argument: request);

                // Prevent account changes between verification and session creation.
                return this._transaction.ExecuteLoginAsync(
                        operation: token => this.LoginAsync(
                                request: request,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);
        }


        private async Task<LoginResult?> LoginAsync(
                LoginRequest request,
                CancellationToken cancellationToken)
        {
                UserAccount? account =
                        await this._credentialsVerifier.VerifyAsync(
                                username: request.Username,
                                password: request.Password,
                                cancellationToken: cancellationToken);

                // Reject invalid credentials and inactive accounts.
                if (account is null || !account.IsActive)
                {
                        return null;
                }

                DateTimeOffset nowUtc =
                        this._timeProvider.GetUtcNow();

                AuthSession session = AuthSession.Create(
                        id: AuthSessionId.CreateNew(),
                        userId: account.Id,
                        nowUtc: nowUtc,
                        idleTimeout: this._settings.IdleTimeout,
                        absoluteTimeout: this._settings.AbsoluteTimeout);

                IssuedRefreshToken refreshToken =
                        this._refreshTokenService.Generate();

                session.RegisterInitialRefreshToken(
                        tokenHash: refreshToken.Hash,
                        nowUtc: nowUtc);

                // Persist the session before issuing the access token.
                await this._sessionRepository.AddAsync(
                        session: session,
                        cancellationToken: cancellationToken);

                IssuedAccessToken accessToken =
                        this._accessTokenIssuer.Issue(account);

                // Credentials are returned only after transaction commit.
                return new LoginResult(
                        AccessToken: accessToken,
                        RefreshToken: refreshToken.Value,
                        SessionExpiresAtUtc: session.AbsoluteExpiresAtUtc);
        }
}

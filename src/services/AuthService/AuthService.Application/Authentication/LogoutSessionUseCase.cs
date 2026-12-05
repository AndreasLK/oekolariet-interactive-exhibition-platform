using AuthService.Application.Sessions;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Authentication;

public sealed class LogoutSessionUseCase
{
        private const int MAX_UPDATE_ATTEMPTS = 4;

        private readonly IAuthSessionRepository _sessionRepository;
        private readonly IRefreshTokenService _refreshTokenService;
        private readonly TimeProvider _timeProvider;

        public LogoutSessionUseCase(
                IAuthSessionRepository sessionRepository,
                IRefreshTokenService refreshTokenService,
                TimeProvider timeProvider)
        {
                ArgumentNullException.ThrowIfNull(sessionRepository);
                ArgumentNullException.ThrowIfNull(refreshTokenService);
                ArgumentNullException.ThrowIfNull(timeProvider);

                // DIP: Application depends on abstractions, not Infrastructure.
                this._sessionRepository = sessionRepository;
                this._refreshTokenService = refreshTokenService;
                this._timeProvider = timeProvider;
        }


        public async Task ExecuteAsync(
                string refreshToken,
                CancellationToken cancellationToken = default)
        {
                // Idempotency: Missing tokens require no session changes.
                if (string.IsNullOrWhiteSpace(refreshToken))
                {
                        return;
                }

                RefreshTokenHash presentedHash =
                        this._refreshTokenService.ComputeHash(
                                token: refreshToken);

                // Bounded Retry: One initial attempt and three recovery attempts.
                for (int attempt = 1;
                        attempt <= MAX_UPDATE_ATTEMPTS;
                        attempt++)
                {
                        cancellationToken.ThrowIfCancellationRequested();

                        VersionedAuthSession? versionedSession =
                                await this.FindActiveSessionAsync(
                                        presentedHash: presentedHash,
                                        cancellationToken: cancellationToken);

                        if (versionedSession is null)
                        {
                                return;
                        }

                        // DDD: The aggregate owns its permanent revocation.
                        versionedSession.Session.Revoke(
                                nowUtc: this._timeProvider.GetUtcNow());

                        try
                        {
                                // Persist using the latest concurrency version.
                                await this._sessionRepository.UpdateAsync(
                                        session: versionedSession,
                                        cancellationToken: cancellationToken);

                                return;
                        }
                        catch (AuthSessionConcurrencyException)
                                when (attempt < MAX_UPDATE_ATTEMPTS)
                        {
                                // Reload after a competing refresh or logout.
                                continue;
                        }
                }
        }


        private async Task<VersionedAuthSession?> FindActiveSessionAsync(
                RefreshTokenHash presentedHash,
                CancellationToken cancellationToken)
        {
                // Consumed hashes remain valid for identifying a logout target.
                VersionedAuthSession? versionedSession =
                        await this._sessionRepository.FindByRefreshTokenHashAsync(
                                tokenHash: presentedHash,
                                cancellationToken: cancellationToken);

                if (versionedSession is null)
                {
                        return null;
                }

                AuthSession session = versionedSession.Session;

                // Idempotency: An inactive session needs no additional write.
                if (!session.IsActiveAt(
                        nowUtc: this._timeProvider.GetUtcNow()))
                {
                        return null;
                }

                // Security: Verify that the token belongs to this aggregate.
                if (!session.IsCurrentRefreshToken(tokenHash: presentedHash)
                        && !session.IsKnownConsumedRefreshToken(
                                tokenHash: presentedHash))
                {
                        return null;
                }

                return versionedSession;
        }
}

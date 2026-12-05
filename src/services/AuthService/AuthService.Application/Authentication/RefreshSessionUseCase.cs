using AuthService.Application.Sessions;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;

namespace AuthService.Application.Authentication;

public sealed class RefreshSessionUseCase
{
        private readonly IAuthSessionRepository _sessionRepository;
        private readonly IRefreshTokenService _refreshTokenService;
        private readonly IUserAccountReader _accountReader;
        private readonly IAccessTokenIssuer _accessTokenIssuer;
        private readonly TimeProvider _timeProvider;

        public RefreshSessionUseCase(
                IAuthSessionRepository sessionRepository,
                IRefreshTokenService refreshTokenService,
                IUserAccountReader accountReader,
                IAccessTokenIssuer accessTokenIssuer,
                TimeProvider timeProvider)
        {
                ArgumentNullException.ThrowIfNull(sessionRepository);
                ArgumentNullException.ThrowIfNull(refreshTokenService);
                ArgumentNullException.ThrowIfNull(accountReader);
                ArgumentNullException.ThrowIfNull(accessTokenIssuer);
                ArgumentNullException.ThrowIfNull(timeProvider);

                // DIP: Application orchestrates existing abstractions.
                this._sessionRepository = sessionRepository;
                this._refreshTokenService = refreshTokenService;
                this._accountReader = accountReader;
                this._accessTokenIssuer = accessTokenIssuer;
                this._timeProvider = timeProvider;
        }


        public async Task<RefreshResult?> ExecuteAsync(
                string refreshToken,
                CancellationToken cancellationToken = default)
        {
                // Guard clause: Reject missing refresh tokens.
                if (string.IsNullOrWhiteSpace(refreshToken))
                {
                        return null;
                }

                RefreshTokenHash presentedHash =
                        this._refreshTokenService.ComputeHash(
                                token: refreshToken);

                // Locate the session using its current or consumed token hash.
                VersionedAuthSession? versionedSession =
                        await this._sessionRepository.FindByRefreshTokenHashAsync(
                                tokenHash: presentedHash,
                                cancellationToken: cancellationToken);

                if (versionedSession is null)
                {
                        return null;
                }

                AuthSession session = versionedSession.Session;

                DateTimeOffset nowUtc =
                        this._timeProvider.GetUtcNow();

                // Domain controls session expiration and revocation.
                if (!session.IsActiveAt(nowUtc: nowUtc))
                {
                        return null;
                }

                // Security: Reusing a consumed token compromises this session.
                if (session.IsKnownConsumedRefreshToken(
                        tokenHash: presentedHash))
                {
                        session.RevokeForRefreshTokenReplay(
                                presentedHash: presentedHash,
                                nowUtc: nowUtc);

                        await this.TryPersistAsync(
                                versionedSession: versionedSession,
                                presentedHash: presentedHash,
                                cancellationToken: cancellationToken);

                        return null;
                }

                if (!session.IsCurrentRefreshToken(
                        tokenHash: presentedHash))
                {
                        return null;
                }

                // Reload the account to respect current roles and permissions.
                UserAccount? account =
                        await this._accountReader.FindByIdAsync(
                                userId: session.UserId,
                                cancellationToken: cancellationToken);

                if (account is null || !account.IsActive)
                {
                        return null;
                }

                IssuedRefreshToken replacementToken =
                        this._refreshTokenService.Generate();

                // DDD: The aggregate owns rotation and consumed token history.
                session.RotateRefreshToken(
                        presentedHash: presentedHash,
                        replacementHash: replacementToken.Hash,
                        nowUtc: nowUtc);

                bool persisted = await this.TryPersistAsync(
                        versionedSession: versionedSession,
                        presentedHash: presentedHash,
                        cancellationToken: cancellationToken);

                // Fail-safe: A losing rotation must never issue credentials.
                if (!persisted)
                {
                        return null;
                }

                // Issue credentials only after successful persistence.
                IssuedAccessToken accessToken =
                        this._accessTokenIssuer.Issue(account);

                return new RefreshResult(
                        AccessToken: accessToken,
                        RefreshToken: replacementToken.Value,
                        SessionExpiresAtUtc: session.AbsoluteExpiresAtUtc);
        }


        private async Task<bool> TryPersistAsync(
                VersionedAuthSession versionedSession,
                RefreshTokenHash presentedHash,
                CancellationToken cancellationToken)
        {
                try
                {
                        // Optimistic concurrency: Preserve the original version.
                        await this._sessionRepository.UpdateAsync(
                                session: versionedSession,
                                cancellationToken: cancellationToken);

                        return true;
                }
                catch (AuthSessionConcurrencyException)
                {
                        // Another request has modified the persisted session.
                        await this.RevokeReplayAfterConflictAsync(
                                presentedHash: presentedHash,
                                cancellationToken: cancellationToken);

                        // Never retry the original token rotation.
                        return false;
                }
        }


        private async Task RevokeReplayAfterConflictAsync(
        RefreshTokenHash presentedHash,
        CancellationToken cancellationToken)
        {
                // Bounded Retry: Prevent unlimited recovery attempts.
                const int MAX_RECOVERY_ATTEMPTS = 3;

                for (int attempt = 1;
                        attempt <= MAX_RECOVERY_ATTEMPTS;
                        attempt++)
                {
                        cancellationToken.ThrowIfCancellationRequested();

                        // Reload the aggregate after every concurrency conflict.
                        VersionedAuthSession? latestSession =
                                await this._sessionRepository.FindByRefreshTokenHashAsync(
                                        tokenHash: presentedHash,
                                        cancellationToken: cancellationToken);

                        if (latestSession is null)
                        {
                                return;
                        }

                        AuthSession session = latestSession.Session;

                        DateTimeOffset nowUtc =
                                this._timeProvider.GetUtcNow();

                        // Domain determines whether revocation is still necessary.
                        if (!session.IsActiveAt(nowUtc: nowUtc))
                        {
                                return;
                        }

                        // A concurrency conflict alone does not establish replay.
                        if (!session.IsKnownConsumedRefreshToken(
                                tokenHash: presentedHash))
                        {
                                return;
                        }

                        // Security: Revoke only the compromised session.
                        session.RevokeForRefreshTokenReplay(
                                presentedHash: presentedHash,
                                nowUtc: nowUtc);

                        try
                        {
                                // Persist using the latest database version.
                                await this._sessionRepository.UpdateAsync(
                                        session: latestSession,
                                        cancellationToken: cancellationToken);

                                return;
                        }
                        catch (AuthSessionConcurrencyException)
                                when (attempt < MAX_RECOVERY_ATTEMPTS)
                        {
                                // Discard the stale aggregate and reload.
                                continue;
                        }
                }
        }
}

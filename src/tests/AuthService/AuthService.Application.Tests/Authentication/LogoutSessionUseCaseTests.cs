using AuthService.Application.Authentication;
using AuthService.Application.Sessions;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace AuthService.Application.Tests.Authentication;

public sealed class LogoutSessionUseCaseTests
{
        private const string CURRENT_TOKEN = "current-refresh-token";
        private const string REPLACEMENT_TOKEN = "replacement-refresh-token";

        private static readonly DateTimeOffset NOW_UTC = new(
                year: 2026,
                month: 12,
                day: 5,
                hour: 10,
                minute: 0,
                second: 0,
                offset: TimeSpan.Zero);


        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ExecuteAsync_KnownToken_RevokesSessionAsync(
                bool useConsumedToken)
        {
                // Arrange: An active session with an existing refresh token.
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(tokenService: tokenService);

                if (useConsumedToken)
                {
                        // Logout also supports a cookie from before rotation.
                        session.RotateRefreshToken(
                                presentedHash: tokenService.ComputeHash(token: CURRENT_TOKEN),
                                replacementHash: tokenService.ComputeHash(token: REPLACEMENT_TOKEN),
                                nowUtc: NOW_UTC.AddMinutes(-1));
                }

                Guid version = Guid.NewGuid();
                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(Session: session, Version: version));

                LogoutSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService);

                // Act
                await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Revoke the identified aggregate only.
                VersionedAuthSession? saved = repository.UpdatedSession;
                Assert.NotNull(saved);
                Assert.Equal(session.Id, saved.Session.Id);
                Assert.Equal(version, saved.Version);
                Assert.Equal(NOW_UTC, saved.Session.RevokedAtUtc);
                Assert.False(saved.Session.IsActiveAt(NOW_UTC));
                Assert.Null(saved.Session.SuspectedReplayDetectedAtUtc);
        }


        [Theory]
        [InlineData("EmptyToken")]
        [InlineData("WhitespaceToken")]
        [InlineData("UnknownToken")]
        [InlineData("AlreadyRevoked")]
        [InlineData("IdleExpired")]
        public async Task ExecuteAsync_NoActiveMatchingSession_DoesNotPersistAsync(
                string scenario)
        {
                // Arrange: Exercise each idempotent logout boundary.
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(tokenService: tokenService);
                string presentedToken = CURRENT_TOKEN;
                DateTimeOffset nowUtc = NOW_UTC;

                switch (scenario)
                {
                        case "EmptyToken":
                                presentedToken = string.Empty;
                                break;
                        case "WhitespaceToken":
                                presentedToken = " ";
                                break;
                        case "UnknownToken":
                                presentedToken = "unknown-refresh-token";
                                break;
                        case "AlreadyRevoked":
                                session.Revoke(nowUtc: NOW_UTC.AddMinutes(-1));
                                break;
                        case "IdleExpired":
                                nowUtc = session.LastUserActivityAtUtc.Add(session.IdleTimeout);
                                break;
                }

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(Session: session, Version: Guid.NewGuid()));
                LogoutSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        nowUtc: nowUtc);

                // Act
                await sut.ExecuteAsync(
                        refreshToken: presentedToken,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Idempotency avoids unnecessary database writes.
                Assert.Null(repository.UpdatedSession);
                Assert.Equal(expected: 0, actual: repository.UpdateAttempts);
        }


        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public async Task ExecuteAsync_ConcurrentRefresh_RevokesLatestVersionAsync(
                int conflicts)
        {
                // Arrange: Independent aggregate snapshots simulate competing commits.
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(tokenService: tokenService);
                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(Session: session, Version: Guid.NewGuid()));

                VersionedAuthSession latest = new(Session: session, Version: Guid.NewGuid());

                for (int index = 0; index < conflicts; index++)
                {
                        latest = CreateRotatedVersion(
                                session: session,
                                tokenService: tokenService);
                        repository.ConflictingVersions.Enqueue(latest);
                }

                LogoutSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService);

                // Act: Logout must reload even if refresh has consumed the cookie.
                await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: The latest version is revoked without overwriting rotation.
                VersionedAuthSession? saved = repository.UpdatedSession;
                Assert.NotNull(saved);
                Assert.Equal(latest.Version, saved.Version);
                Assert.Equal(session.Id, saved.Session.Id);
                Assert.Equal(NOW_UTC, saved.Session.RevokedAtUtc);
                Assert.Null(saved.Session.SuspectedReplayDetectedAtUtc);
                Assert.True(saved.Session.IsCurrentRefreshToken(
                        tokenService.ComputeHash(token: REPLACEMENT_TOKEN)));
                Assert.True(saved.Session.IsKnownConsumedRefreshToken(
                        tokenService.ComputeHash(token: CURRENT_TOKEN)));
                Assert.False(saved.Session.IsActiveAt(NOW_UTC));
                Assert.Equal(expected: conflicts + 1, actual: repository.UpdateAttempts);
        }


        [Fact]
        public async Task ExecuteAsync_ConcurrentLogout_DoesNotRevokeTwiceAsync()
        {
                // Arrange: Another request revokes the same session first.
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(tokenService: tokenService);
                VersionedAuthSession latest = CreateRotatedVersion(
                        session: session,
                        tokenService: tokenService);
                DateTimeOffset originalRevocation = NOW_UTC.AddSeconds(-1);
                latest.Session.Revoke(nowUtc: originalRevocation);

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(Session: session, Version: Guid.NewGuid()));
                repository.ConflictingVersions.Enqueue(latest);

                LogoutSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService);

                // Act: A completed concurrent logout is already a successful outcome.
                await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Preserve the original revocation without another write.
                Assert.Null(repository.UpdatedSession);
                Assert.Equal(expected: 1, actual: repository.UpdateAttempts);
                Assert.Equal(originalRevocation, latest.Session.RevokedAtUtc);
        }


        [Fact]
        public async Task ExecuteAsync_RepeatedConflicts_StopsAfterRecoveryLimitAsync()
        {
                // Arrange: One initial attempt plus at most three recovery attempts.
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(tokenService: tokenService);
                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(Session: session, Version: Guid.NewGuid()));

                // Supply one additional conflict to detect an excessive retry loop.
                for (int index = 0; index < 5; index++)
                {
                        repository.ConflictingVersions.Enqueue(CreateRotatedVersion(
                                session: session,
                                tokenService: tokenService));
                }

                LogoutSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService);

                // Act & Assert: Never report successful logout after failed persistence.
                await Assert.ThrowsAsync<AuthSessionConcurrencyException>(
                        testCode: () => sut.ExecuteAsync(
                                refreshToken: CURRENT_TOKEN,
                                cancellationToken: TestContext.Current.CancellationToken));

                Assert.Equal(expected: 4, actual: repository.UpdateAttempts);
                Assert.Null(repository.UpdatedSession);
                Assert.Single(repository.ConflictingVersions);
        }


        private static AuthSession CreateSession(StubRefreshTokenService tokenService)
        {
                // DDD: Use the real aggregate and its invariants.
                AuthSession session = AuthSession.Create(
                        id: AuthSessionId.CreateNew(),
                        userId: UserId.CreateNew(),
                        nowUtc: NOW_UTC.AddMinutes(-10),
                        idleTimeout: TimeSpan.FromMinutes(30),
                        absoluteTimeout: TimeSpan.FromHours(3));
                session.RegisterInitialRefreshToken(
                        tokenHash: tokenService.ComputeHash(token: CURRENT_TOKEN),
                        nowUtc: session.CreatedAtUtc);
                return session;
        }


        private static VersionedAuthSession CreateRotatedVersion(
                AuthSession session,
                StubRefreshTokenService tokenService)
        {
                // Create an independent snapshot rather than reusing a stale object.
                AuthSession latest = AuthSession.Create(
                        id: session.Id,
                        userId: session.UserId,
                        nowUtc: session.CreatedAtUtc,
                        idleTimeout: session.IdleTimeout,
                        absoluteTimeout: session.AbsoluteExpiresAtUtc - session.CreatedAtUtc);
                RefreshTokenHash originalHash = tokenService.ComputeHash(token: CURRENT_TOKEN);
                latest.RegisterInitialRefreshToken(
                        tokenHash: originalHash,
                        nowUtc: latest.CreatedAtUtc);
                latest.RotateRefreshToken(
                        presentedHash: originalHash,
                        replacementHash: tokenService.ComputeHash(token: REPLACEMENT_TOKEN),
                        nowUtc: NOW_UTC.AddMinutes(-1));
                return new VersionedAuthSession(Session: latest, Version: Guid.NewGuid());
        }


        private static LogoutSessionUseCase CreateSut(
                RecordingSessionRepository repository,
                StubRefreshTokenService tokenService,
                DateTimeOffset? nowUtc = null)
        {
                // DIP: Keep unit tests independent of Infrastructure.
                return new LogoutSessionUseCase(
                        sessionRepository: repository,
                        refreshTokenService: tokenService,
                        timeProvider: new FixedTimeProvider(nowUtc ?? NOW_UTC));
        }


        private sealed class RecordingSessionRepository : IAuthSessionRepository
        {
                private VersionedAuthSession _session;

                public VersionedAuthSession? UpdatedSession { get; private set; }
                public int UpdateAttempts { get; private set; }
                public Queue<VersionedAuthSession> ConflictingVersions { get; } = new();

                public RecordingSessionRepository(VersionedAuthSession session)
                {
                        this._session = session;
                }

                public Task<VersionedAuthSession?> FindByIdAsync(
                        AuthSessionId sessionId,
                        CancellationToken cancellationToken = default)
                {
                        return Task.FromResult<VersionedAuthSession?>(
                                this._session.Session.Id == sessionId ? this._session : null);
                }

                public Task<VersionedAuthSession?> FindByRefreshTokenHashAsync(
                        RefreshTokenHash tokenHash,
                        CancellationToken cancellationToken = default)
                {
                        // Match current and consumed hashes like persistence.
                        bool matches = this._session.Session.IsCurrentRefreshToken(tokenHash)
                                || this._session.Session.IsKnownConsumedRefreshToken(tokenHash);
                        return Task.FromResult<VersionedAuthSession?>(matches ? this._session : null);
                }

                public Task AddAsync(
                        AuthSession session,
                        CancellationToken cancellationToken = default)
                {
                        throw new NotSupportedException();
                }

                public Task UpdateAsync(
                        VersionedAuthSession session,
                        CancellationToken cancellationToken = default)
                {
                        this.UpdateAttempts++;

                        // Each conflict replaces the stale snapshot with a committed version.
                        if (this.ConflictingVersions.TryDequeue(out VersionedAuthSession? latest))
                        {
                                this._session = latest;
                                throw new AuthSessionConcurrencyException(
                                        message: "Simulated concurrency conflict.");
                        }

                        this.UpdatedSession = session;
                        return Task.CompletedTask;
                }
        }


        private sealed class StubRefreshTokenService : IRefreshTokenService
        {
                public IssuedRefreshToken Generate()
                {
                        // Logout must never generate new credentials.
                        throw new NotSupportedException();
                }

                public RefreshTokenHash ComputeHash(string token)
                {
                        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
                        return RefreshTokenHash.FromHex(Convert.ToHexString(bytes));
                }
        }


        private sealed class FixedTimeProvider : TimeProvider
        {
                private readonly DateTimeOffset _nowUtc;

                public FixedTimeProvider(DateTimeOffset nowUtc)
                {
                        this._nowUtc = nowUtc;
                }

                public override DateTimeOffset GetUtcNow()
                {
                        return this._nowUtc;
                }
        }
}

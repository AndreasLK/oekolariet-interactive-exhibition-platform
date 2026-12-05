using AuthService.Application.Authentication;
using AuthService.Application.Sessions;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace AuthService.Application.Tests.Authentication;

public sealed class RefreshSessionUseCaseTests
{
        private const string CURRENT_TOKEN = "current-refresh-token";
        private const string REPLACEMENT_TOKEN = "replacement-refresh-token";
        private const string WINNING_TOKEN = "winning-refresh-token";
        private const string ACCESS_TOKEN = "new-access-token";

        // Deterministic time ensures repeatable session tests.
        private static readonly DateTimeOffset NOW_UTC = new(
                year: 2026,
                month: 12,
                day: 4,
                hour: 10,
                minute: 15,
                second: 0,
                offset: TimeSpan.Zero);


        [Fact]
        public async Task ExecuteAsync_ValidToken_RotatesAndPersistsSessionAsync()
        {
                // Arrange: An active account with an existing session.
                UserAccount account = CreateAccount();
                StubRefreshTokenService tokenService = new();

                AuthSession session = CreateSession(
                        account: account,
                        tokenService: tokenService);

                RefreshTokenHash currentHash =
                        tokenService.ComputeHash(CURRENT_TOKEN);

                DateTimeOffset originalActivity = session.LastUserActivityAtUtc;
                DateTimeOffset originalExpiration = session.AbsoluteExpiresAtUtc;
                Guid version = Guid.NewGuid();

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(
                                Session: session,
                                Version: version));

                StubAccessTokenIssuer issuer = new();

                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        account: account,
                        issuer: issuer);

                // Act
                RefreshResult? result = await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Rotation must be persisted before issuing credentials.
                Assert.NotNull(result);
                VersionedAuthSession? saved = repository.UpdatedSession;
                Assert.NotNull(saved);
                Assert.Equal(version, saved.Version);
                Assert.Equal(session.Id, saved.Session.Id);

                // Domain retains consumed hashes for replay detection.
                Assert.True(saved.Session.IsKnownConsumedRefreshToken(currentHash));
                Assert.True(saved.Session.IsCurrentRefreshToken(
                        tokenService.ComputeHash(REPLACEMENT_TOKEN)));

                // Background refresh must not extend session lifetime.
                Assert.Equal(originalExpiration, saved.Session.AbsoluteExpiresAtUtc);
                Assert.Equal(originalActivity, saved.Session.LastUserActivityAtUtc);

                // New credentials use the currently loaded account.
                Assert.Same(account, issuer.IssuedFor);
                Assert.Equal(ACCESS_TOKEN, result.AccessToken.Value);
                Assert.Equal(REPLACEMENT_TOKEN, result.RefreshToken);
                Assert.Equal(originalExpiration, result.SessionExpiresAtUtc);
        }


        [Fact]
        public async Task ExecuteAsync_UnknownToken_ReturnsNullAsync()
        {
                // Arrange: No session matches the supplied token.
                RecordingSessionRepository repository = new(null);
                StubAccessTokenIssuer issuer = new();

                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: new StubRefreshTokenService(),
                        account: null,
                        issuer: issuer);

                // Act
                RefreshResult? result = await sut.ExecuteAsync(
                        refreshToken: "unknown-token",
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Unknown tokens must never obtain credentials.
                Assert.Null(result);
                Assert.Null(repository.UpdatedSession);
                Assert.Null(issuer.IssuedFor);
        }


        [Fact]
        public async Task ExecuteAsync_ConsumedToken_RevokesSessionAsync()
        {
                // Arrange: An active session with a consumed refresh token.
                UserAccount account = CreateAccount();
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(
                        account: account,
                        tokenService: tokenService);

                RefreshTokenHash consumedHash = tokenService.ComputeHash(CURRENT_TOKEN);
                RefreshTokenHash replacementHash = tokenService.ComputeHash(REPLACEMENT_TOKEN);

                // Domain retains the previous token after rotation.
                session.RotateRefreshToken(
                        presentedHash: consumedHash,
                        replacementHash: replacementHash,
                        nowUtc: NOW_UTC.AddMinutes(-1));

                Guid version = Guid.NewGuid();
                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(
                                Session: session,
                                Version: version));
                StubAccessTokenIssuer issuer = new();

                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        account: account,
                        issuer: issuer);

                // Act: Attempt to reuse the consumed token.
                RefreshResult? result = await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Replay must revoke the affected session.
                Assert.Null(result);
                Assert.Null(issuer.IssuedFor);
                VersionedAuthSession? saved = repository.UpdatedSession;
                Assert.NotNull(saved);
                Assert.Equal(version, saved.Version);
                Assert.Equal(session.Id, saved.Session.Id);
                Assert.Equal(NOW_UTC, saved.Session.RevokedAtUtc);
                Assert.Equal(NOW_UTC, saved.Session.SuspectedReplayDetectedAtUtc);
                Assert.False(saved.Session.IsActiveAt(NOW_UTC));
        }


        [Theory]
        [InlineData("IdleExpired")]
        [InlineData("AbsoluteExpired")]
        [InlineData("Revoked")]
        [InlineData("InactiveAccount")]
        [InlineData("MissingAccount")]
        public async Task ExecuteAsync_InvalidSessionOrAccount_ReturnsNullAsync(
                string scenario)
        {
                // Arrange: Exercise each security boundary independently.
                DateTimeOffset nowUtc = NOW_UTC;
                UserAccount account = CreateAccount(isActive: scenario != "InactiveAccount");
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(
                        account: account,
                        tokenService: tokenService);

                switch (scenario)
                {
                        case "IdleExpired":
                                nowUtc = session.LastUserActivityAtUtc.Add(session.IdleTimeout);
                                break;

                        case "AbsoluteExpired":
                                // Keep idle active to isolate absolute expiration.
                                for (DateTimeOffset activityUtc = session.CreatedAtUtc.AddMinutes(25);
                                        activityUtc < session.AbsoluteExpiresAtUtc;
                                        activityUtc = activityUtc.AddMinutes(25))
                                {
                                        session.RecordUserActivity(activityUtc);
                                }

                                nowUtc = session.AbsoluteExpiresAtUtc;
                                break;

                        case "Revoked":
                                session.Revoke(nowUtc);
                                break;
                }

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(
                                Session: session,
                                Version: Guid.NewGuid()));
                StubAccessTokenIssuer issuer = new();

                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        account: scenario == "MissingAccount" ? null : account,
                        issuer: issuer,
                        nowUtc: nowUtc);

                // Act
                RefreshResult? result = await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Invalid sessions must never obtain credentials.
                Assert.Null(result);
                Assert.Null(repository.UpdatedSession);
                Assert.Null(issuer.IssuedFor);

                // Rejected requests must not rotate the current token.
                Assert.True(session.IsCurrentRefreshToken(
                        tokenService.ComputeHash(CURRENT_TOKEN)));
        }


        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ExecuteAsync_PersistenceFails_DoesNotIssueCredentialsAsync(
                bool isReplay)
        {
                // Arrange: Persistence fails during rotation or revocation.
                UserAccount account = CreateAccount();
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(
                        account: account,
                        tokenService: tokenService);

                if (isReplay)
                {
                        session.RotateRefreshToken(
                                presentedHash: tokenService.ComputeHash(CURRENT_TOKEN),
                                replacementHash: tokenService.ComputeHash(REPLACEMENT_TOKEN),
                                nowUtc: NOW_UTC.AddMinutes(-1));
                }

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(
                                Session: session,
                                Version: Guid.NewGuid()))
                {
                        ThrowOnUpdate = true
                };
                StubAccessTokenIssuer issuer = new();

                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        account: account,
                        issuer: issuer);

                // Act & Assert: Persistence failure must prevent success.
                await Assert.ThrowsAsync<InvalidOperationException>(
                        testCode: () => sut.ExecuteAsync(
                                refreshToken: CURRENT_TOKEN,
                                cancellationToken: TestContext.Current.CancellationToken));

                // Fail-safe: Never issue credentials before persistence succeeds.
                Assert.Null(repository.UpdatedSession);
                Assert.Null(issuer.IssuedFor);
        }


        [Fact]
        public async Task ExecuteAsync_ConcurrentRotation_DetectsReplayAsync()
        {
                // Arrange: Two requests have loaded the same session.
                UserAccount account = CreateAccount();
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(
                        account: account,
                        tokenService: tokenService);

                RefreshTokenHash originalHash = tokenService.ComputeHash(CURRENT_TOKEN);
                RefreshTokenHash winningHash = tokenService.ComputeHash(WINNING_TOKEN);
                RefreshTokenHash losingHash = tokenService.ComputeHash(REPLACEMENT_TOKEN);

                VersionedAuthSession winningVersion = CreateWinningVersion(
                        session: session,
                        tokenService: tokenService);

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(
                                Session: session,
                                Version: Guid.NewGuid()));

                repository.SessionsAfterConflict.Enqueue(winningVersion);
                StubAccessTokenIssuer issuer = new();

                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        account: account,
                        issuer: issuer);

                // Act: The competing rotation causes a concurrency conflict.
                RefreshResult? result = await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: The losing request must never receive credentials.
                Assert.Null(result);
                Assert.Null(issuer.IssuedFor);
                VersionedAuthSession? saved = repository.UpdatedSession;
                Assert.NotNull(saved);

                // Optimistic concurrency: Reload and use the latest version.
                Assert.Equal(winningVersion.Version, saved.Version);
                Assert.Equal(session.Id, saved.Session.Id);
                Assert.Equal(NOW_UTC, saved.Session.RevokedAtUtc);
                Assert.Equal(NOW_UTC, saved.Session.SuspectedReplayDetectedAtUtc);

                // The losing request must not overwrite the winning token.
                Assert.True(saved.Session.IsCurrentRefreshToken(winningHash));
                Assert.False(saved.Session.IsCurrentRefreshToken(losingHash));
                Assert.True(saved.Session.IsKnownConsumedRefreshToken(originalHash));
                Assert.False(saved.Session.IsActiveAt(NOW_UTC));
        }


        [Fact]
        public async Task ExecuteAsync_ReplayRecoveryConflicts_ReloadsAgainAsync()
        {
                // Arrange: The original rotation and first recovery both lose.
                UserAccount account = CreateAccount();
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(
                        account: account,
                        tokenService: tokenService);

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(
                                Session: session,
                                Version: Guid.NewGuid()));

                VersionedAuthSession firstWinner = CreateWinningVersion(
                        session: session,
                        tokenService: tokenService);
                VersionedAuthSession latestWinner = CreateWinningVersion(
                        session: session,
                        tokenService: tokenService);

                repository.SessionsAfterConflict.Enqueue(firstWinner);
                repository.SessionsAfterConflict.Enqueue(latestWinner);

                StubAccessTokenIssuer issuer = new();
                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        account: account,
                        issuer: issuer);

                // Act: Recovery must reload after each failed revocation.
                RefreshResult? result = await sut.ExecuteAsync(
                        refreshToken: CURRENT_TOKEN,
                        cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Only revocation may be retried, never token rotation.
                Assert.Null(result);
                Assert.Null(issuer.IssuedFor);
                Assert.Equal(3, repository.UpdateAttempts);
                Assert.Empty(repository.SessionsAfterConflict);

                VersionedAuthSession? saved = repository.UpdatedSession;
                Assert.NotNull(saved);
                Assert.Equal(latestWinner.Version, saved.Version);
                Assert.Equal(session.Id, saved.Session.Id);
                Assert.Equal(NOW_UTC, saved.Session.RevokedAtUtc);
                Assert.Equal(NOW_UTC, saved.Session.SuspectedReplayDetectedAtUtc);
                Assert.True(saved.Session.IsCurrentRefreshToken(
                        tokenService.ComputeHash(WINNING_TOKEN)));
                Assert.True(saved.Session.IsKnownConsumedRefreshToken(
                        tokenService.ComputeHash(CURRENT_TOKEN)));
                Assert.False(saved.Session.IsActiveAt(NOW_UTC));
        }


        [Fact]
        public async Task ExecuteAsync_ReplayRecoveryExhausted_ThrowsWithoutCredentialsAsync()
        {
                // Arrange: Contention persists beyond the bounded recovery budget.
                UserAccount account = CreateAccount();
                StubRefreshTokenService tokenService = new();
                AuthSession session = CreateSession(
                        account: account,
                        tokenService: tokenService);

                RecordingSessionRepository repository = new(
                        new VersionedAuthSession(
                                Session: session,
                                Version: Guid.NewGuid()));

                // Leave one extra conflict to detect accidental unbounded retries.
                for (int i = 0; i < 5; i++)
                {
                        repository.SessionsAfterConflict.Enqueue(CreateWinningVersion(
                                session: session,
                                tokenService: tokenService));
                }

                StubAccessTokenIssuer issuer = new();
                RefreshSessionUseCase sut = CreateSut(
                        repository: repository,
                        tokenService: tokenService,
                        account: account,
                        issuer: issuer);

                // Act & Assert: Exhaustion must remain a visible persistence failure.
                await Assert.ThrowsAsync<AuthSessionConcurrencyException>(
                        testCode: () => sut.ExecuteAsync(
                                refreshToken: CURRENT_TOKEN,
                                cancellationToken: TestContext.Current.CancellationToken));

                // One original update plus at most three recovery attempts.
                Assert.Equal(4, repository.UpdateAttempts);
                Assert.Single(repository.SessionsAfterConflict);
                Assert.Null(repository.UpdatedSession);
                Assert.Null(issuer.IssuedFor);
        }


        // DRY: Centralize shared test data without hiding scenario-specific rules.
        private static UserAccount CreateAccount(bool isActive = true)
        {
                return UserAccount.Restore(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "staff"),
                        role: RoleProfile.Staff,
                        isActive: isActive,
                        permissionOverrides: []);
        }


        private static AuthSession CreateSession(
                UserAccount account,
                StubRefreshTokenService tokenService)
        {
                // Use the real Domain aggregate rather than mocking its rules.
                AuthSession session = AuthSession.Create(
                        id: AuthSessionId.CreateNew(),
                        userId: account.Id,
                        nowUtc: NOW_UTC.AddMinutes(-10),
                        idleTimeout: TimeSpan.FromMinutes(30),
                        absoluteTimeout: TimeSpan.FromHours(3));

                session.RegisterInitialRefreshToken(
                        tokenHash: tokenService.ComputeHash(CURRENT_TOKEN),
                        nowUtc: session.CreatedAtUtc);

                return session;
        }


        private static VersionedAuthSession CreateWinningVersion(
                AuthSession session,
                StubRefreshTokenService tokenService)
        {
                // Independent snapshots prevent failed writes from mutating persisted state.
                AuthSession winner = AuthSession.Create(
                        id: session.Id,
                        userId: session.UserId,
                        nowUtc: session.CreatedAtUtc,
                        idleTimeout: session.IdleTimeout,
                        absoluteTimeout: session.AbsoluteExpiresAtUtc - session.CreatedAtUtc);

                RefreshTokenHash originalHash = tokenService.ComputeHash(CURRENT_TOKEN);
                winner.RegisterInitialRefreshToken(
                        tokenHash: originalHash,
                        nowUtc: winner.CreatedAtUtc);
                winner.RotateRefreshToken(
                        presentedHash: originalHash,
                        replacementHash: tokenService.ComputeHash(WINNING_TOKEN),
                        nowUtc: NOW_UTC);

                return new VersionedAuthSession(
                        Session: winner,
                        Version: Guid.NewGuid());
        }


        private static RefreshSessionUseCase CreateSut(
                RecordingSessionRepository repository,
                StubRefreshTokenService tokenService,
                UserAccount? account,
                StubAccessTokenIssuer issuer,
                DateTimeOffset? nowUtc = null)
        {
                // DIP: Inject test doubles instead of Infrastructure dependencies.
                return new RefreshSessionUseCase(
                        sessionRepository: repository,
                        refreshTokenService: tokenService,
                        accountReader: new StubAccountReader(account),
                        accessTokenIssuer: issuer,
                        timeProvider: new FixedTimeProvider(nowUtc ?? NOW_UTC));
        }


        private sealed class RecordingSessionRepository : IAuthSessionRepository
        {
                private VersionedAuthSession? _session;

                public VersionedAuthSession? UpdatedSession { get; private set; }
                public Queue<VersionedAuthSession> SessionsAfterConflict { get; } = new();
                public int UpdateAttempts { get; private set; }
                public bool ThrowOnUpdate { get; set; }

                public RecordingSessionRepository(VersionedAuthSession? session)
                {
                        this._session = session;
                }

                public Task<VersionedAuthSession?> FindByIdAsync(
                        AuthSessionId sessionId,
                        CancellationToken cancellationToken = default)
                {
                        throw new NotSupportedException();
                }

                public Task<VersionedAuthSession?> FindByRefreshTokenHashAsync(
                        RefreshTokenHash tokenHash,
                        CancellationToken cancellationToken = default)
                {
                        if (this._session is null)
                        {
                                return Task.FromResult<VersionedAuthSession?>(null);
                        }

                        // Match current and consumed hashes like the real repository.
                        bool matches = this._session.Session.IsCurrentRefreshToken(tokenHash)
                                || this._session.Session.IsKnownConsumedRefreshToken(tokenHash);

                        return Task.FromResult<VersionedAuthSession?>(
                                matches ? this._session : null);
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

                        // Each queued snapshot simulates a competing committed update.
                        if (this.SessionsAfterConflict.TryDequeue(out VersionedAuthSession? next))
                        {
                                this._session = next;
                                throw new AuthSessionConcurrencyException(
                                        message: "Simulated concurrency conflict.");
                        }

                        // Simulate an ordinary database persistence failure.
                        if (this.ThrowOnUpdate)
                        {
                                throw new InvalidOperationException(
                                        message: "Simulated database failure.");
                        }

                        // Capture the aggregate and its original database version.
                        this.UpdatedSession = session;
                        return Task.CompletedTask;
                }
        }


        private sealed class StubAccountReader : IUserAccountReader
        {
                private readonly UserAccount? _account;

                public StubAccountReader(UserAccount? account)
                {
                        this._account = account;
                }

                public Task<UserAccount?> FindByIdAsync(
                        UserId userId,
                        CancellationToken cancellationToken = default)
                {
                        // Simulate reading the current account from persistence.
                        return Task.FromResult(
                                this._account?.Id == userId ? this._account : null);
                }
        }


        private sealed class StubRefreshTokenService : IRefreshTokenService
        {
                public IssuedRefreshToken Generate()
                {
                        // Deterministic token generation for repeatable assertions.
                        return new IssuedRefreshToken(
                                value: REPLACEMENT_TOKEN,
                                hash: this.ComputeHash(REPLACEMENT_TOKEN));
                }

                public RefreshTokenHash ComputeHash(string token)
                {
                        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
                        return RefreshTokenHash.FromHex(Convert.ToHexString(bytes));
                }
        }


        private sealed class StubAccessTokenIssuer : IAccessTokenIssuer
        {
                public UserAccount? IssuedFor { get; private set; }

                public IssuedAccessToken Issue(UserAccount account)
                {
                        // Record the account used to issue new credentials.
                        this.IssuedFor = account;
                        return new IssuedAccessToken(
                                Value: ACCESS_TOKEN,
                                ExpiresAtUtc: NOW_UTC.AddMinutes(15));
                }
        }


        private sealed class FixedTimeProvider : TimeProvider
        {
                private readonly DateTimeOffset _nowUtc;

                public FixedTimeProvider(DateTimeOffset nowUtc)
                {
                        this._nowUtc = nowUtc;
                }

                // Deterministic clock removes dependency on system time.
                public override DateTimeOffset GetUtcNow()
                {
                        return this._nowUtc;
                }
        }
}

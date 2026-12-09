
using AuthService.Application.Authentication;
using AuthService.Application.Sessions;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using Xunit;

namespace AuthService.Application.Tests.Authentication;

public sealed class LoginUseCaseTests
{
        [Fact]
        public async Task ExecuteAsync_InvalidCredentials_ReturnsNull()
        {
                // Arrange
                IAccountCredentialsVerifier verifier =
                    new RejectingCredentialsVerifier();

                RecordingSessionRepository repository = new();
                LoginUseCase sut = CreateSut(verifier, repository);


                LoginRequest request = new(
                    Username: "staff",
                    Password: "wrong-password");

                // Act
                LoginResult? result = await sut.ExecuteAsync(
                    request,
                    TestContext.Current.CancellationToken);

                // Assert
                Assert.Null(result);
                Assert.Null(repository.SavedSession);
        }

        private sealed class RejectingCredentialsVerifier
            : IAccountCredentialsVerifier
        {
                public Task<UserAccount?> VerifyAsync(
                    string username,
                    string password,
                    CancellationToken cancellationToken = default)
                {
                        // Test double: Simulates invalid credentials.
                        return Task.FromResult<UserAccount?>(null);
                }
        }

        [Fact]
        public async Task ExecuteAsync_ValidCredentials_ReturnsLoginResult()
        {
                // Arrange: Create a valid Staff account.
                UserAccount account = new(
                    id: UserId.From(value: Guid.NewGuid()),
                    username: Username.Create(value: "staff"),
                    role: RoleProfile.Staff);

                IAccountCredentialsVerifier verifier =
                    new AcceptingCredentialsVerifier(account);

                RecordingSessionRepository repository = new();
                LoginUseCase sut = CreateSut(verifier, repository);


                LoginRequest request = new(
                    Username: "staff",
                    Password: "correct-password");

                // Act
                LoginResult? result = await sut.ExecuteAsync(
                    request,
                    TestContext.Current.CancellationToken);

                // Assert
                Assert.NotNull(result);


                AuthSession? savedSession = repository.SavedSession;

                Assert.NotNull(savedSession);

                // Verify that the session belongs to the authenticated user.
                Assert.Equal(account.Id, savedSession.UserId);


                // Verify configured session lifetimes.
                Assert.Equal(TimeSpan.FromMinutes(30), savedSession.IdleTimeout);

                Assert.Equal(
                    TimeSpan.FromHours(3),
                    savedSession.AbsoluteExpiresAtUtc - savedSession.CreatedAtUtc);


                // Verify the returned credentials.
                Assert.Equal("test-access-token", result.AccessToken.Value);
                Assert.Equal("test-refresh-token", result.RefreshToken);

                // The persisted session must define the absolute expiration.
                Assert.Equal(
                    savedSession.AbsoluteExpiresAtUtc,
                    result.SessionExpiresAtUtc);

                // Never store the raw refresh token in the session.
                RefreshTokenHash expectedHash =
                    new StubRefreshTokenService().ComputeHash(result.RefreshToken);

                Assert.True(savedSession.IsCurrentRefreshToken(expectedHash));

        }

        private sealed class AcceptingCredentialsVerifier
                : IAccountCredentialsVerifier
        {
                private readonly UserAccount _account;

                public AcceptingCredentialsVerifier(UserAccount account)
                {
                        this._account = account;
                }

                public Task<UserAccount?> VerifyAsync(
                    string username,
                    string password,
                    CancellationToken cancellationToken = default)
                {
                        // Simulates a successful credential verification.
                        return Task.FromResult<UserAccount?>(this._account);
                }
        }




        private sealed class RecordingSessionRepository
            : IAuthSessionRepository
        {
                public AuthSession? SavedSession { get; private set; }
                public bool ThrowOnAdd { get; set; }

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
                        throw new NotSupportedException();
                }


                public Task AddAsync(
                    AuthSession session,
                    CancellationToken cancellationToken = default)
                {
                        // Simulate a database failure when requested by a test.
                        if (this.ThrowOnAdd)
                        {
                                throw new InvalidOperationException(
                                    message: "Simulated database failure.");
                        }

                        this.SavedSession = session;
                        return Task.CompletedTask;
                }


                public Task UpdateAsync(
                    VersionedAuthSession session,
                    CancellationToken cancellationToken = default)
                {
                        throw new NotSupportedException();
                }
        }



        private static LoginUseCase CreateSut(
        IAccountCredentialsVerifier verifier,
        IAuthSessionRepository repository)
        {
                return new LoginUseCase(
                        credentialsVerifier: verifier,
                        sessionRepository: repository,
                        refreshTokenService: new StubRefreshTokenService(),
                        accessTokenIssuer: new StubAccessTokenIssuer(),
                        timeProvider: new FixedTimeProvider(),
                        settings: new LoginSessionSettings(
                                IdleTimeout: TimeSpan.FromMinutes(30),
                                AbsoluteTimeout: TimeSpan.FromHours(3)),
                        transaction: new StubLoginTransaction());
        }


        // Unit tests isolate login behavior from database transactions.
        private sealed class StubLoginTransaction : ILoginTransaction
        {
                public Task<LoginResult?> ExecuteLoginAsync(
                        Func<CancellationToken, Task<LoginResult?>> operation,
                        CancellationToken cancellationToken = default)
                {
                        cancellationToken.ThrowIfCancellationRequested();

                        return operation(cancellationToken);
                }
        }

        // Deterministic clock for repeatable tests.
        private sealed class FixedTimeProvider : TimeProvider
        {
                public override DateTimeOffset GetUtcNow() =>
                    new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        }

        private sealed class StubAccessTokenIssuer : IAccessTokenIssuer
        {
                public IssuedAccessToken Issue(UserAccount account)
                {
                        return new IssuedAccessToken(
                            Value: "test-access-token",
                            ExpiresAtUtc: new DateTimeOffset(
                                2026, 12, 3, 10, 15, 0, TimeSpan.Zero));
                }
        }

        private sealed class StubRefreshTokenService : IRefreshTokenService
        {

                public IssuedRefreshToken Generate()
                {
                        const string TOKEN = "test-refresh-token";

                        return new IssuedRefreshToken(
                            value: TOKEN,
                            hash: this.ComputeHash(token: TOKEN));
                }


                public RefreshTokenHash ComputeHash(string token)
                {
                        byte[] bytes = System.Security.Cryptography.SHA256.HashData(
                            System.Text.Encoding.UTF8.GetBytes(token));

                        return RefreshTokenHash.FromHex(
                            Convert.ToHexString(bytes));
                }
        }


        [Fact]
        public async Task ExecuteAsync_InactiveAccount_ReturnsNullWithoutCreatingSession()
        {
                // Arrange: Valid credentials, but the account is disabled.
                UserAccount account = UserAccount.Restore(
                    id: UserId.CreateNew(),
                    username: Username.Create(value: "staff"),
                    role: RoleProfile.Staff,
                    isActive: false,
                    permissionOverrides: []);

                IAccountCredentialsVerifier verifier =
                    new AcceptingCredentialsVerifier(account);

                RecordingSessionRepository repository = new();

                LoginUseCase sut = CreateSut(verifier, repository);

                LoginRequest request = new(
                    Username: "staff",
                    Password: "correct-password");

                // Act
                LoginResult? result = await sut.ExecuteAsync(
                    request,
                    TestContext.Current.CancellationToken);

                // Assert: Disabled accounts must never obtain a session.
                Assert.Null(result);
                Assert.Null(repository.SavedSession);
        }




        [Fact]
        public async Task ExecuteAsync_DatabaseFails_ThrowsWithoutSavingSession()
        {
                // Arrange: Valid account, but persistence will fail.
                UserAccount account = new(
                    id: UserId.CreateNew(),
                    username: Username.Create(value: "staff"),
                    role: RoleProfile.Staff);

                IAccountCredentialsVerifier verifier =
                    new AcceptingCredentialsVerifier(account);

                RecordingSessionRepository repository = new()
                {
                        ThrowOnAdd = true
                };

                LoginUseCase sut = CreateSut(verifier, repository);

                LoginRequest request = new(
                    Username: "staff",
                    Password: "correct-password");

                // Act & Assert: Login must not return success.
                await Assert.ThrowsAsync<InvalidOperationException>(
                    testCode: () => sut.ExecuteAsync(
                        request,
                        TestContext.Current.CancellationToken));

                Assert.Null(repository.SavedSession);
        }

}

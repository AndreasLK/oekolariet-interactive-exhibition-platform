using AuthService.Application.Accounts;
using AuthService.Application.Authentication;
using AuthService.Application.Sessions;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Authentication;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Persistence.Repositories;
using AuthService.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.Infrastructure.Tests.Persistence.Transactions;

public sealed class AccountConcurrencyTests
{
        private const string ORIGINAL_PASSWORD = "OriginalPassword123!";
        private const string NEW_PASSWORD = "NewPassword123!";
        private const int SQLITE_BUSY = 5;


        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task LoginCannotEscapeAdministrativeRevocationAsync(
                bool resetPassword)
        {
                await RunWithDatabaseAsync(async (first, second, token) =>
                {
                        // Arrange
                        UserAccount administrator = await SeedAsync(
                                services: first,
                                username: "Administrator",
                                role: RoleProfile.Administrator,
                                cancellationToken: token);

                        UserAccount staff = await SeedAsync(
                                services: first,
                                username: "Employee",
                                role: RoleProfile.Staff,
                                cancellationToken: token);

                        async Task<AccountWriteResult> ChangeAccountAsync(
                                CancellationToken ct)
                        {
                                if (resetPassword)
                                {
                                        return await second
                                                .GetRequiredService<ResetAccountPasswordUseCase>()
                                                .ExecuteAsync(
                                                        actorId: administrator.Id,
                                                        targetId: staff.Id,
                                                        newPassword: NEW_PASSWORD,
                                                        cancellationToken: ct);
                                }

                                return await second
                                        .GetRequiredService<UpdateAccountUseCase>()
                                        .ExecuteAsync(
                                                actorId: administrator.Id,
                                                targetId: staff.Id,
                                                username: staff.Username.Value,
                                                role: staff.Role,
                                                isActive: false,
                                                cancellationToken: ct);
                        }

                        InterleavingCredentialsVerifier verifier = new(
                                inner: first.GetRequiredService<IAccountCredentialsVerifier>(),
                                afterVerification: async ct =>
                                {
                                        // Attempt administration between credential
                                        // verification and session creation.
                                        SqliteException exception =
                                                await Assert.ThrowsAsync<SqliteException>(
                                                        testCode: () => ChangeAccountAsync(ct));

                                        Assert.Equal(
                                                expected: SQLITE_BUSY,
                                                actual: exception.SqliteErrorCode);
                                });

                        LoginUseCase login = new(
                                credentialsVerifier: verifier,
                                sessionRepository: first.GetRequiredService<IAuthSessionRepository>(),
                                refreshTokenService: first.GetRequiredService<IRefreshTokenService>(),
                                accessTokenIssuer: first.GetRequiredService<IAccessTokenIssuer>(),
                                timeProvider: TimeProvider.System,
                                settings: first.GetRequiredService<LoginSessionSettings>(),
                                transaction: first.GetRequiredService<ILoginTransaction>());

                        LoginRequest request = new(
                                Username: staff.Username.Value,
                                Password: ORIGINAL_PASSWORD);

                        // Act: Login commits before administration can proceed.
                        LoginResult? loginResult = await login.ExecuteAsync(
                                request: request,
                                cancellationToken: token);

                        Assert.NotNull(loginResult);
                        Assert.True(condition: verifier.CallbackExecuted);

                        AccountWriteResult changeResult =
                                await ChangeAccountAsync(token);

                        Assert.Equal(
                                expected: AccountWriteStatus.Succeeded,
                                actual: changeResult.Status);

                        // Assert: The newly created session was also revoked.
                        AuthDbContext dbContext =
                                second.GetRequiredService<AuthDbContext>();

                        var session = await dbContext.AuthSessions
                                .AsNoTracking()
                                .SingleAsync(token);

                        Assert.NotNull(session.RevokedAtUtc);

                        // A subsequent login using the old credentials must fail.
                        LoginResult? rejectedLogin = await first
                                .GetRequiredService<LoginUseCase>()
                                .ExecuteAsync(
                                        request: request,
                                        cancellationToken: token);

                        Assert.Null(rejectedLogin);

                        Assert.Equal(
                                expected: 1,
                                actual: await dbContext.AuthSessions.CountAsync(token));
                });
        }


        [Fact]
        public async Task AdministratorsCannotDeactivateEachOtherAsync()
        {
                await RunWithDatabaseAsync(async (first, second, token) =>
                {
                        // Arrange
                        UserAccount administratorA = await SeedAsync(
                                services: first,
                                username: "AdministratorA",
                                role: RoleProfile.Administrator,
                                cancellationToken: token);

                        UserAccount administratorB = await SeedAsync(
                                services: first,
                                username: "AdministratorB",
                                role: RoleProfile.Administrator,
                                cancellationToken: token);

                        UpdateAccountUseCase secondUpdate =
                                second.GetRequiredService<UpdateAccountUseCase>();

                        InterleavingTransaction transaction = new(
                                inner: first.GetRequiredService<IAccountAdministrationTransaction>(),
                                beforeCommit: async ct =>
                                {
                                        // B attempts to deactivate A while A's
                                        // administrative transaction is still open.
                                        SqliteException exception =
                                                await Assert.ThrowsAsync<SqliteException>(
                                                        testCode: () => DeactivateAsync(
                                                                useCase: secondUpdate,
                                                                actor: administratorB,
                                                                target: administratorA,
                                                                cancellationToken: ct));

                                        Assert.Equal(
                                                expected: SQLITE_BUSY,
                                                actual: exception.SqliteErrorCode);
                                });

                        UpdateAccountUseCase firstUpdate = new(
                                accountReader: first.GetRequiredService<IUserAccountReader>(),
                                accountUpdater: first.GetRequiredService<IUserAccountUpdater>(),
                                transaction: transaction,
                                guard: first.GetRequiredService<LastFullyAuthorizedAccountGuard>(),
                                sessionRevoker: first.GetRequiredService<IAccountSessionRevoker>());

                        // Act
                        AccountWriteResult firstResult =
                                await DeactivateAsync(
                                        useCase: firstUpdate,
                                        actor: administratorA,
                                        target: administratorB,
                                        cancellationToken: token);

                        Assert.Equal(
                                expected: AccountWriteStatus.Succeeded,
                                actual: firstResult.Status);

                        Assert.True(condition: transaction.CallbackExecuted);

                        // B retries after A has committed.
                        AccountWriteResult secondResult =
                                await DeactivateAsync(
                                        useCase: secondUpdate,
                                        actor: administratorB,
                                        target: administratorA,
                                        cancellationToken: token);

                        // Assert: B no longer has administrative access.
                        Assert.Equal(
                                expected: AccountWriteStatus.Forbidden,
                                actual: secondResult.Status);

                        IReadOnlyList<UserAccount> accounts =
                                await second.GetRequiredService<IUserAccountListReader>()
                                        .ListAsync(token);

                        UserAccount remaining = Assert.Single(
                                accounts.Where(account =>
                                        account.IsFullyAuthorized()));

                        Assert.Equal(
                                expected: administratorA.Id,
                                actual: remaining.Id);
                });
        }


        private static Task<AccountWriteResult> DeactivateAsync(
                UpdateAccountUseCase useCase,
                UserAccount actor,
                UserAccount target,
                CancellationToken cancellationToken)
        {
                return useCase.ExecuteAsync(
                        actorId: actor.Id,
                        targetId: target.Id,
                        username: target.Username.Value,
                        role: target.Role,
                        isActive: false,
                        cancellationToken: cancellationToken);
        }


        private static async Task<UserAccount> SeedAsync(
                IServiceProvider services,
                string username,
                RoleProfile role,
                CancellationToken cancellationToken)
        {
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: username),
                        role: role);

                IUserAccountCreator creator =
                        services.GetRequiredService<IUserAccountCreator>();

                AccountWriteResult result = await services
                        .GetRequiredService<IAccountAdministrationTransaction>()
                        .ExecuteAsync(
                                operation: token => creator.CreateAsync(
                                        account: account,
                                        password: ORIGINAL_PASSWORD,
                                        cancellationToken: token),
                                cancellationToken: cancellationToken);

                Assert.Equal(
                        expected: AccountWriteStatus.Succeeded,
                        actual: result.Status);

                return account;
        }


        private static async Task RunWithDatabaseAsync(
                Func<IServiceProvider, IServiceProvider,
                        CancellationToken, Task> test)
        {
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                string databasePath = Path.Combine(
                        Path.GetTempPath(),
                        $"auth-concurrency-{Guid.NewGuid():N}.db");

                string connectionString = new SqliteConnectionStringBuilder
                {
                        DataSource = databasePath,
                        Pooling = false,
                        DefaultTimeout = 1,
                        ForeignKeys = true
                }.ToString();

                try
                {
                        ServiceCollection services = new();

                        services.AddLogging();

                        services.AddDbContext<AuthDbContext>(
                                options => options.UseSqlite(connectionString));

                        services.AddIdentityCore<AuthIdentityUser>()
                                .AddEntityFrameworkStores<AuthDbContext>();

                        RegisterServices(services);

                        await using ServiceProvider provider =
                                services.BuildServiceProvider();

                        // Independent scopes use independent DbContexts.
                        await using AsyncServiceScope first =
                                provider.CreateAsyncScope();

                        await using AsyncServiceScope second =
                                provider.CreateAsyncScope();

                        await first.ServiceProvider
                                .GetRequiredService<AuthDbContext>()
                                .Database.EnsureCreatedAsync(cancellationToken);

                        await test(
                                first.ServiceProvider,
                                second.ServiceProvider,
                                cancellationToken);
                }
                finally
                {
                        File.Delete(databasePath);
                }
        }


        private static void RegisterServices(ServiceCollection services)
        {
                services.AddScoped<IUserAccountReader, IdentityUserAccountReader>();
                services.AddScoped<IUserAccountListReader, IdentityUserAccountReader>();
                services.AddScoped<IUserAccountCreator, IdentityUserAccountCreator>();
                services.AddScoped<IUserAccountUpdater, IdentityUserAccountUpdater>();

                services.AddScoped<IUserAccountPasswordResetter,
                        IdentityUserAccountPasswordResetter>();

                services.AddScoped<IAccountAdministrationTransaction,
                        AccountAdministrationTransaction>();

                services.AddScoped<ILoginTransaction,
                        AccountAdministrationTransaction>();

                services.AddScoped<IAccountSessionRevoker, AccountSessionRevoker>();
                services.AddScoped<IAuthSessionRepository, AuthSessionRepository>();

                services.AddScoped<IAccountCredentialsVerifier,
                        IdentityAccountCredentialsVerifier>();

                services.AddScoped<LastFullyAuthorizedAccountGuard>();
                services.AddScoped<UpdateAccountUseCase>();
                services.AddScoped<ResetAccountPasswordUseCase>();
                services.AddScoped<LoginUseCase>();

                services.AddSingleton<TimeProvider>(TimeProvider.System);
                services.AddSingleton<IRefreshTokenService, RefreshTokenService>();

                services.AddSingleton(
                        new LoginSessionSettings(
                                IdleTimeout: TimeSpan.FromMinutes(30),
                                AbsoluteTimeout: TimeSpan.FromHours(3)));

                // Isolated signing key for integration testing only.
                services.AddSingleton<IAccessTokenIssuer>(
                        new JwtAccessTokenIssuer(
                                issuer: "TestIssuer",
                                audience: "TestAudience",
                                signingKeyBytes: System.Security.Cryptography
                                        .RandomNumberGenerator.GetBytes(32),
                                accessTokenLifetime: TimeSpan.FromMinutes(15),
                                timeProvider: TimeProvider.System));
        }


        private sealed class InterleavingCredentialsVerifier
                : IAccountCredentialsVerifier
        {
                private readonly IAccountCredentialsVerifier _inner;
                private readonly Func<CancellationToken, Task> _afterVerification;

                public bool CallbackExecuted { get; private set; }

                public InterleavingCredentialsVerifier(
                        IAccountCredentialsVerifier inner,
                        Func<CancellationToken, Task> afterVerification)
                {
                        this._inner = inner;
                        this._afterVerification = afterVerification;
                }

                public async Task<UserAccount?> VerifyAsync(
                        string username,
                        string password,
                        CancellationToken cancellationToken = default)
                {
                        UserAccount? account = await this._inner.VerifyAsync(
                                username: username,
                                password: password,
                                cancellationToken: cancellationToken);

                        if (account is not null)
                        {
                                this.CallbackExecuted = true;

                                await this._afterVerification(cancellationToken);
                        }

                        return account;
                }
        }


        private sealed class InterleavingTransaction
                : IAccountAdministrationTransaction
        {
                private readonly IAccountAdministrationTransaction _inner;
                private readonly Func<CancellationToken, Task> _beforeCommit;

                public bool CallbackExecuted { get; private set; }

                public InterleavingTransaction(
                        IAccountAdministrationTransaction inner,
                        Func<CancellationToken, Task> beforeCommit)
                {
                        this._inner = inner;
                        this._beforeCommit = beforeCommit;
                }

                public Task<AccountWriteResult> ExecuteAsync(
                        Func<CancellationToken, Task<AccountWriteResult>> operation,
                        CancellationToken cancellationToken = default)
                {
                        return this._inner.ExecuteAsync(
                                operation: async token =>
                                {
                                        AccountWriteResult result =
                                                await operation(token);

                                        if (result.Status == AccountWriteStatus.Succeeded)
                                        {
                                                this.CallbackExecuted = true;

                                                await this._beforeCommit(token);
                                        }

                                        return result;
                                },
                                cancellationToken: cancellationToken);
                }
        }
}

using AuthService.Application.Accounts;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Persistence.Repositories;
using AuthService.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.Infrastructure.Tests.Identity;

public sealed class IdentityUserAccountDeleterTests
{
        private const string TEST_PASSWORD = "TestPassword123!";


        [Theory]
        [InlineData(false, false, AccountWriteStatus.Succeeded)]
        [InlineData(true, false, AccountWriteStatus.Conflict)]
        [InlineData(false, true, AccountWriteStatus.NotFound)]
        public async Task DeletionPreservesReferentialIntegrityAsync(
                bool hasSessionHistory,
                bool unknownAccount,
                AccountWriteStatus expectedStatus)
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:;Foreign Keys=True");

                await connection.OpenAsync(cancellationToken);

                ServiceCollection services = new();

                services.AddLogging();

                services.AddDbContext<AuthDbContext>(
                        options => options.UseSqlite(connection));

                services.AddIdentityCore<AuthIdentityUser>()
                        .AddEntityFrameworkStores<AuthDbContext>();

                await using ServiceProvider provider =
                        services.BuildServiceProvider();

                await using AsyncServiceScope scope =
                        provider.CreateAsyncScope();

                AuthDbContext dbContext = scope.ServiceProvider
                        .GetRequiredService<AuthDbContext>();

                await dbContext.Database.EnsureCreatedAsync(
                        cancellationToken);

                UserManager<AuthIdentityUser> userManager =
                        scope.ServiceProvider
                                .GetRequiredService<UserManager<AuthIdentityUser>>();

                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: "TestEmployee"),
                        role: RoleProfile.Staff);

                account.SetPermissionOverride(
                        permission: Permission.PublishGame,
                        isAllowed: false);

                AccountAdministrationTransaction transaction =
                        new(dbContext);

                IdentityUserAccountCreator creator = new(userManager);

                AccountWriteResult creationResult =
                        await transaction.ExecuteAsync(
                                operation: token => creator.CreateAsync(
                                        account: account,
                                        password: TEST_PASSWORD,
                                        cancellationToken: token),
                                cancellationToken: cancellationToken);

                Assert.Equal(
                        expected: AccountWriteStatus.Succeeded,
                        actual: creationResult.Status);

                if (hasSessionHistory)
                {
                        await CreateRevokedSessionAsync(
                                dbContext: dbContext,
                                accountId: account.Id,
                                cancellationToken: cancellationToken);
                }

                dbContext.ChangeTracker.Clear();

                IdentityUserAccountDeleter sut = new(
                        dbContext: dbContext,
                        userManager: userManager);

                // Act
                AccountWriteResult result =
                        await transaction.ExecuteAsync(
                                operation: token => sut.DeleteAsync(
                                        accountId: unknownAccount
                                                ? UserId.CreateNew()
                                                : account.Id,
                                        cancellationToken: token),
                                cancellationToken: cancellationToken);

                // Assert
                Assert.Equal(
                        expected: expectedStatus,
                        actual: result.Status);

                bool deleted =
                        expectedStatus == AccountWriteStatus.Succeeded;

                // Account and permission records must remain consistent.
                Assert.Equal(
                        expected: deleted ? 0 : 1,
                        actual: await dbContext.Users.CountAsync(
                                cancellationToken));

                Assert.Equal(
                        expected: deleted ? 0 : 1,
                        actual: await dbContext.Set<AuthPermissionOverride>()
                                .CountAsync(cancellationToken));

                Assert.Equal(
                        expected: hasSessionHistory ? 1 : 0,
                        actual: await dbContext.AuthSessions.CountAsync(
                                cancellationToken));

                if (hasSessionHistory)
                {
                        Assert.NotNull(result.ErrorCodes);

                        Assert.Contains(
                                expected: "SessionHistoryExists",
                                collection: result.ErrorCodes);
                }
        }


        private static async Task CreateRevokedSessionAsync(
                AuthDbContext dbContext,
                UserId accountId,
                CancellationToken cancellationToken)
        {
                DateTimeOffset nowUtc = DateTimeOffset.UtcNow;

                AuthSession session = AuthSession.Create(
                        id: AuthSessionId.CreateNew(),
                        userId: accountId,
                        nowUtc: nowUtc,
                        idleTimeout: TimeSpan.FromMinutes(30),
                        absoluteTimeout: TimeSpan.FromHours(3));

                session.RegisterInitialRefreshToken(
                        tokenHash: RefreshTokenHash.FromHex(
                                value: new string(c: 'A', count: 64)),
                        nowUtc: nowUtc);

                // Even revoked sessions remain part of the account history.
                session.Revoke(nowUtc: nowUtc);

                AuthSessionRepository repository = new(dbContext);

                await repository.AddAsync(
                        session: session,
                        cancellationToken: cancellationToken);
        }
}

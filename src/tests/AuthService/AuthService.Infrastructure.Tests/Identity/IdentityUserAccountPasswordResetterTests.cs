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

public sealed class IdentityUserAccountPasswordResetterTests
{
        private const string ORIGINAL_PASSWORD = "OriginalPassword123!";
        private const string NEW_PASSWORD = "NewPassword123!";


        [Theory]
        [InlineData(NEW_PASSWORD, false, AccountWriteStatus.Succeeded)]
        [InlineData("weak", false, AccountWriteStatus.ValidationFailed)]
        [InlineData(NEW_PASSWORD, true, AccountWriteStatus.Conflict)]
        public async Task PasswordResetAndSessionRevocationAreAtomicAsync(
                string newPassword,
                bool forceRollback,
                AccountWriteStatus expectedStatus)
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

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

                AccountAdministrationTransaction transaction =
                        new(dbContext);

                IdentityUserAccountCreator creator = new(userManager);

                AccountWriteResult creationResult =
                        await transaction.ExecuteAsync(
                                operation: token => creator.CreateAsync(
                                        account: account,
                                        password: ORIGINAL_PASSWORD,
                                        cancellationToken: token),
                                cancellationToken: cancellationToken);

                Assert.Equal(
                        expected: AccountWriteStatus.Succeeded,
                        actual: creationResult.Status);

                AuthIdentityUser original = await dbContext.Users
                        .AsNoTracking()
                        .SingleAsync(cancellationToken);

                await CreateSessionAsync(
                        dbContext: dbContext,
                        accountId: account.Id,
                        cancellationToken: cancellationToken);

                dbContext.ChangeTracker.Clear();

                IdentityUserAccountPasswordResetter sut = new(
                        dbContext: dbContext,
                        userManager: userManager);

                AccountSessionRevoker revoker = new(
                        dbContext: dbContext,
                        timeProvider: TimeProvider.System);

                // Act
                AccountWriteResult result = await transaction.ExecuteAsync(
                        operation: async token =>
                        {
                                AccountWriteResult resetResult =
                                        await sut.ResetPasswordAsync(
                                                accountId: account.Id,
                                                newPassword: newPassword,
                                                cancellationToken: token);

                                if (resetResult.Status != AccountWriteStatus.Succeeded)
                                {
                                        return resetResult;
                                }

                                await revoker.RevokeAllAsync(
                                        accountId: account.Id,
                                        cancellationToken: token);

                                // Force writes before testing rollback.
                                await dbContext.SaveChangesAsync(token);

                                return forceRollback
                                        ? new AccountWriteResult(
                                                Status: AccountWriteStatus.Conflict)
                                        : resetResult;
                        },
                        cancellationToken: cancellationToken);

                // Assert
                Assert.Equal(
                        expected: expectedStatus,
                        actual: result.Status);

                bool succeeded =
                        expectedStatus == AccountWriteStatus.Succeeded;

                AuthIdentityUser persisted = await dbContext.Users
                        .AsNoTracking()
                        .SingleAsync(cancellationToken);

                Assert.NotNull(persisted.PasswordHash);

                Assert.Equal(
                        expected: !succeeded,
                        actual: persisted.PasswordHash == original.PasswordHash);

                Assert.Equal(
                        expected: !succeeded,
                        actual: persisted.SecurityStamp == original.SecurityStamp);

                Assert.Equal(
                        expected: !succeeded,
                        actual: await userManager.CheckPasswordAsync(
                                user: persisted,
                                password: ORIGINAL_PASSWORD));

                Assert.Equal(
                        expected: succeeded,
                        actual: await userManager.CheckPasswordAsync(
                                user: persisted,
                                password: newPassword));

                var session = await dbContext.AuthSessions
                        .AsNoTracking()
                        .SingleAsync(cancellationToken);

                Assert.Equal(
                        expected: succeeded,
                        actual: session.RevokedAtUtc.HasValue);
        }


        private static async Task CreateSessionAsync(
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

                AuthSessionRepository repository = new(dbContext);

                await repository.AddAsync(
                        session: session,
                        cancellationToken: cancellationToken);
        }
}

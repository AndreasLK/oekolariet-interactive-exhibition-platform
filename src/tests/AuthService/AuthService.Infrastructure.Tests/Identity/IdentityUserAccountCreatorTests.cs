using AuthService.Application.Accounts;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Persistence.Transactions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.Infrastructure.Tests.Identity;

public sealed class IdentityUserAccountCreatorTests
{
        private const string TEST_USERNAME = "TestEmployee";
        private const string TEST_PASSWORD = "TestPassword123!";

        [Theory]
        [InlineData(TEST_PASSWORD, false, AccountWriteStatus.Succeeded, 1)]
        [InlineData("weak", false, AccountWriteStatus.ValidationFailed, 0)]
        [InlineData(TEST_PASSWORD, true, AccountWriteStatus.Conflict, 1)]
        public async Task CreatePersistsOnlyValidAccountsAsync(
                string password,
                bool duplicateUsername,
                AccountWriteStatus expectedStatus,
                int expectedCount)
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

                IdentityUserAccountCreator sut = new(userManager);

                AccountAdministrationTransaction transaction =
                        new(dbContext);

                if (duplicateUsername)
                {
                        AccountWriteResult seedResult =
                                await transaction.ExecuteAsync(
                                        operation: token => sut.CreateAsync(
                                                account: CreateAccount(),
                                                password: TEST_PASSWORD,
                                                cancellationToken: token),
                                        cancellationToken: cancellationToken);

                        Assert.Equal(
                                expected: AccountWriteStatus.Succeeded,
                                actual: seedResult.Status);
                }

                UserAccount account = CreateAccount();

                // Act
                AccountWriteResult result = await transaction.ExecuteAsync(
                        operation: token => sut.CreateAsync(
                                account: account,
                                password: password,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);

                // Assert
                Assert.Equal(
                        expected: expectedStatus,
                        actual: result.Status);

                Assert.Equal(
                        expected: expectedCount,
                        actual: await dbContext.Users.CountAsync(
                                cancellationToken));

                AuthIdentityUser? persistedUser = await dbContext.Users
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                                predicate: user => user.Id == account.Id.Value,
                                cancellationToken: cancellationToken);

                if (expectedStatus == AccountWriteStatus.Succeeded)
                {
                        Assert.NotNull(persistedUser);

                        Assert.Equal(
                                expected: account.Id,
                                actual: result.AccountId);

                        Assert.Equal(
                                expected: account.Role,
                                actual: persistedUser.Role);

                        Assert.NotNull(persistedUser.PasswordHash);

                        // Credentials must never be persisted as plaintext.
                        Assert.NotEqual(
                                expected: password,
                                actual: persistedUser.PasswordHash);

                        Assert.True(condition: await userManager.CheckPasswordAsync(
                                user: persistedUser,
                                password: password));
                }
                else
                {
                        Assert.Null(persistedUser);
                }
        }


        private static UserAccount CreateAccount()
        {
                return new UserAccount(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: TEST_USERNAME),
                        role: RoleProfile.Staff);
        }
}

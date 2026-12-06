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

public sealed class IdentityUserAccountUpdaterTests
{
        private const string TEST_PASSWORD = "TestPassword123!";


        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task UpdatePersistsApprovedDomainStateAsync(
                bool changeRole)
        {
                await RunWithDatabaseAsync(async (dbContext, userManager, token) =>
                {
                        // Arrange
                        UserAccount account = await CreateAccountAsync(
                                dbContext: dbContext,
                                userManager: userManager,
                                username: "OriginalStaff",
                                cancellationToken: token);

                        account.Rename(
                                username: Username.Create(value: "UpdatedStaff"));

                        account.Deactivate();

                        account.SetPermissionOverride(
                                permission: Permission.PublishGame,
                                isAllowed: false);

                        account.ResetPermissionOverride(
                                permission: Permission.DeleteGame);

                        account.SetPermissionOverride(
                                permission: Permission.ManageAccounts,
                                isAllowed: true);

                        if (changeRole)
                        {
                                account.ChangeRole(
                                        role: RoleProfile.LimitedStaff);
                        }

                        // Act
                        AccountWriteResult result = await UpdateAsync(
                                dbContext: dbContext,
                                userManager: userManager,
                                account: account,
                                cancellationToken: token);

                        // Assert
                        Assert.Equal(
                                expected: AccountWriteStatus.Succeeded,
                                actual: result.Status);

                        AuthIdentityUser persisted = await LoadAccountAsync(
                                dbContext: dbContext,
                                accountId: account.Id,
                                cancellationToken: token);

                        Assert.Equal(
                                expected: "UpdatedStaff",
                                actual: persisted.UserName);

                        Assert.Equal(
                                expected: "UPDATEDSTAFF",
                                actual: persisted.NormalizedUserName);

                        Assert.Equal(
                                expected: account.Role,
                                actual: persisted.Role);

                        Assert.False(condition: persisted.IsActive);

                        AssertPermissionOverrides(
                                account: account,
                                persisted: persisted);

                        // Account updates must preserve existing credentials.
                        Assert.True(condition: await userManager.CheckPasswordAsync(
                                user: persisted,
                                password: TEST_PASSWORD));
                });
        }


        [Theory]
        [InlineData(true, AccountWriteStatus.Conflict)]
        [InlineData(false, AccountWriteStatus.NotFound)]
        public async Task RejectedUpdatePreservesPersistedStateAsync(
                bool duplicateUsername,
                AccountWriteStatus expectedStatus)
        {
                await RunWithDatabaseAsync(async (dbContext, userManager, token) =>
                {
                        // Arrange
                        UserAccount original = await CreateAccountAsync(
                                dbContext: dbContext,
                                userManager: userManager,
                                username: "OriginalStaff",
                                cancellationToken: token);

                        await CreateAccountAsync(
                                dbContext: dbContext,
                                userManager: userManager,
                                username: "ExistingStaff",
                                cancellationToken: token);

                        UserAccount proposed = UserAccount.Restore(
                                id: duplicateUsername
                                        ? original.Id
                                        : UserId.CreateNew(),
                                username: Username.Create(value: "ExistingStaff"),
                                role: RoleProfile.LimitedStaff,
                                isActive: false,
                                permissionOverrides: []);

                        // Act
                        AccountWriteResult result = await UpdateAsync(
                                dbContext: dbContext,
                                userManager: userManager,
                                account: proposed,
                                cancellationToken: token);

                        // Assert
                        Assert.Equal(
                                expected: expectedStatus,
                                actual: result.Status);

                        AuthIdentityUser persisted = await LoadAccountAsync(
                                dbContext: dbContext,
                                accountId: original.Id,
                                cancellationToken: token);

                        Assert.Equal(
                                expected: original.Username.Value,
                                actual: persisted.UserName);

                        Assert.Equal(
                                expected: original.Role,
                                actual: persisted.Role);

                        Assert.True(condition: persisted.IsActive);

                        AssertPermissionOverrides(
                                account: original,
                                persisted: persisted);

                        Assert.Equal(
                                expected: 2,
                                actual: await dbContext.Users.CountAsync(token));
                });
        }


        private static async Task RunWithDatabaseAsync(
                Func<AuthDbContext, UserManager<AuthIdentityUser>,
                        CancellationToken, Task> test)
        {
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

                await test(dbContext, userManager, cancellationToken);
        }


        private static async Task<UserAccount> CreateAccountAsync(
                AuthDbContext dbContext,
                UserManager<AuthIdentityUser> userManager,
                string username,
                CancellationToken cancellationToken)
        {
                UserAccount account = new(
                        id: UserId.CreateNew(),
                        username: Username.Create(value: username),
                        role: RoleProfile.Staff);

                account.SetPermissionOverride(
                        permission: Permission.PublishGame,
                        isAllowed: true);

                account.SetPermissionOverride(
                        permission: Permission.DeleteGame,
                        isAllowed: false);

                IdentityUserAccountCreator creator = new(userManager);

                AccountAdministrationTransaction transaction =
                        new(dbContext);

                AccountWriteResult result = await transaction.ExecuteAsync(
                        operation: token => creator.CreateAsync(
                                account: account,
                                password: TEST_PASSWORD,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);

                Assert.Equal(
                        expected: AccountWriteStatus.Succeeded,
                        actual: result.Status);

                return account;
        }


        private static Task<AccountWriteResult> UpdateAsync(
                AuthDbContext dbContext,
                UserManager<AuthIdentityUser> userManager,
                UserAccount account,
                CancellationToken cancellationToken)
        {
                IdentityUserAccountUpdater updater = new(
                        dbContext: dbContext,
                        userManager: userManager);

                AccountAdministrationTransaction transaction =
                        new(dbContext);

                return transaction.ExecuteAsync(
                        operation: token => updater.UpdateAsync(
                                account: account,
                                cancellationToken: token),
                        cancellationToken: cancellationToken);
        }


        private static Task<AuthIdentityUser> LoadAccountAsync(
                AuthDbContext dbContext,
                UserId accountId,
                CancellationToken cancellationToken)
        {
                // Reload persisted state instead of relying on tracked entities.
                return dbContext.Users
                        .AsNoTracking()
                        .Include(user => user.PermissionOverrides)
                        .SingleAsync(
                                predicate: user => user.Id == accountId.Value,
                                cancellationToken: cancellationToken);
        }


        private static void AssertPermissionOverrides(
                UserAccount account,
                AuthIdentityUser persisted)
        {
                PermissionOverride[] expected = account.PermissionOverrides
                        .OrderBy(item => item.Permission)
                        .ToArray();

                PermissionOverride[] actual = persisted.PermissionOverrides
                        .Select(item => new PermissionOverride(
                                Permission: item.Permission,
                                IsAllowed: item.IsAllowed))
                        .OrderBy(item => item.Permission)
                        .ToArray();

                Assert.Equal(expected: expected, actual: actual);
        }
}

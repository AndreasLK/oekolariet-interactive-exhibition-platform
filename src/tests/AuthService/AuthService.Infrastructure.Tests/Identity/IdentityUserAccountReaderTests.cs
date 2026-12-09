using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.Infrastructure.Tests.Identity;

public sealed class IdentityUserAccountReaderTests
{
        private const string TEST_USERNAME = "ReaderTestStaff";
        private const string TEST_PASSWORD = "TestPassword123!";

        [Theory]
        [InlineData(RoleProfile.LimitedStaff, true, true, true)]
        [InlineData(RoleProfile.Staff, true, false, false)]
        [InlineData(RoleProfile.LimitedStaff, false, true, false)]
        public async Task FindByIdPreservesAccountStateAndPermissionsAsync(
                RoleProfile role,
                bool isActive,
                bool isAllowed,
                bool expectedPermission)
        {
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

                await connection.OpenAsync(cancellationToken);

                await using ServiceProvider provider =
                        CreateProvider(connection);

                Guid userId = await CreateAccountAsync(
                        provider: provider,
                        role: role,
                        isActive: isActive,
                        isAllowed: isAllowed,
                        cancellationToken: cancellationToken);

                // A fresh scope prevents EF tracking from hiding loading errors.
                await using AsyncServiceScope scope =
                        provider.CreateAsyncScope();

                IUserAccountReader reader = scope.ServiceProvider
                        .GetRequiredService<IUserAccountReader>();

                UserAccount? account = await reader.FindByIdAsync(
                        userId: UserId.From(value: userId),
                        cancellationToken: cancellationToken);

                Assert.NotNull(account);

                Assert.Equal(
                        expected: UserId.From(value: userId),
                        actual: account.Id);

                Assert.Equal(
                        expected: TEST_USERNAME,
                        actual: account.Username.Value);

                Assert.Equal(
                        expected: role,
                        actual: account.Role);

                Assert.Equal(
                        expected: isActive,
                        actual: account.IsActive);

                PermissionOverride permissionOverride =
                        Assert.Single(account.PermissionOverrides);

                Assert.Equal(
                        expected: Permission.PublishGame,
                        actual: permissionOverride.Permission);

                Assert.Equal(
                        expected: isAllowed,
                        actual: permissionOverride.IsAllowed);

                // Persisted permissions must never bypass deactivation.
                Assert.Equal(
                        expected: expectedPermission,
                        actual: account.HasPermission(
                                permission: Permission.PublishGame));
        }

        [Fact]
        public async Task FindByIdReturnsNullForUnknownUserAsync()
        {
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

                await connection.OpenAsync(cancellationToken);

                await using ServiceProvider provider =
                        CreateProvider(connection);

                await CreateAccountAsync(
                        provider: provider,
                        role: RoleProfile.Staff,
                        isActive: true,
                        isAllowed: false,
                        cancellationToken: cancellationToken);

                await using AsyncServiceScope scope =
                        provider.CreateAsyncScope();

                IUserAccountReader reader = scope.ServiceProvider
                        .GetRequiredService<IUserAccountReader>();

                UserAccount? account = await reader.FindByIdAsync(
                        userId: UserId.CreateNew(),
                        cancellationToken: cancellationToken);

                Assert.Null(account);
        }

        private static ServiceProvider CreateProvider(
                SqliteConnection connection)
        {
                ServiceCollection services = new();

                services.AddLogging();

                services.AddDbContext<AuthDbContext>(
                        options => options.UseSqlite(connection));

                services.AddIdentityCore<AuthIdentityUser>()
                        .AddEntityFrameworkStores<AuthDbContext>();

                services.AddScoped<
                        IUserAccountReader,
                        IdentityUserAccountReader>();

                return services.BuildServiceProvider();
        }

        private static async Task<Guid> CreateAccountAsync(
                ServiceProvider provider,
                RoleProfile role,
                bool isActive,
                bool isAllowed,
                CancellationToken cancellationToken)
        {
                await using AsyncServiceScope scope =
                        provider.CreateAsyncScope();

                AuthDbContext dbContext = scope.ServiceProvider
                        .GetRequiredService<AuthDbContext>();

                await dbContext.Database.EnsureCreatedAsync(
                        cancellationToken);

                UserManager<AuthIdentityUser> userManager =
                        scope.ServiceProvider
                                .GetRequiredService<UserManager<AuthIdentityUser>>();

                Guid userId = Guid.NewGuid();

                AuthIdentityUser user = new()
                {
                        Id = userId,
                        UserName = TEST_USERNAME,
                        Role = role,
                        IsActive = isActive
                };

                IdentityResult result = await userManager.CreateAsync(
                        user: user,
                        password: TEST_PASSWORD);

                Assert.True(result.Succeeded);

                dbContext.Set<AuthPermissionOverride>().Add(
                        new AuthPermissionOverride
                        {
                                UserId = userId,
                                Permission = Permission.PublishGame,
                                IsAllowed = isAllowed
                        });

                await dbContext.SaveChangesAsync(cancellationToken);

                return userId;
        }
}

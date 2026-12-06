
using AuthService.Application.Authentication;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.Infrastructure.Tests.Identity;

public sealed class IdentityAccountCredentialsVerifierTests
{

        [Theory]
        [InlineData(RoleProfile.LimitedStaff, true)]
        [InlineData(RoleProfile.Staff, false)]
        public async Task VerifyAsync_LoadsIndividualPermissionOverrides(
            RoleProfile role,
            bool isAllowed)
        {
                // Arrange: Use a real isolated SQLite database.
                await using SqliteConnection connection =
                    new("Data Source=:memory:");

                await connection.OpenAsync(
                    TestContext.Current.CancellationToken);

                ServiceCollection services = new();

                services.AddLogging();

                services.AddDbContext<AuthDbContext>(
                    options => options.UseSqlite(connection));

                services.AddIdentityCore<AuthIdentityUser>()
                    .AddEntityFrameworkStores<AuthDbContext>();

                services.AddScoped<
                    IAccountCredentialsVerifier,
                    IdentityAccountCredentialsVerifier>();

                await using ServiceProvider provider =
                    services.BuildServiceProvider();

                Guid userId = Guid.NewGuid();

                using (IServiceScope setupScope = provider.CreateScope())
                {
                        AuthDbContext dbContext =
                            setupScope.ServiceProvider
                                .GetRequiredService<AuthDbContext>();

                        await dbContext.Database.EnsureCreatedAsync(
                            TestContext.Current.CancellationToken);

                        UserManager<AuthIdentityUser> userManager =
                            setupScope.ServiceProvider
                                .GetRequiredService<UserManager<AuthIdentityUser>>();

                        AuthIdentityUser identityUser = new()
                        {
                                Id = userId,
                                UserName = "staff",
                                Role = role,
                                IsActive = true
                        };

                        IdentityResult creation = await userManager.CreateAsync(
                            identityUser,
                            "Correct123!");

                        Assert.True(creation.Succeeded);

                        // Grant or deny PublishGame independently of role defaults.
                        dbContext.Set<AuthPermissionOverride>().Add(
                            new AuthPermissionOverride
                            {
                                    UserId = userId,
                                    Permission = Permission.PublishGame,
                                    IsAllowed = isAllowed
                            });

                        await dbContext.SaveChangesAsync(
                            TestContext.Current.CancellationToken);
                }

                // A fresh scope prevents EF Core tracking from hiding loading issues.
                using IServiceScope loginScope = provider.CreateScope();

                IAccountCredentialsVerifier verifier =
                    loginScope.ServiceProvider
                        .GetRequiredService<IAccountCredentialsVerifier>();

                // Act
                UserAccount? account = await verifier.VerifyAsync(
                    username: "staff",
                    password: "Correct123!",
                    cancellationToken: TestContext.Current.CancellationToken);

                // Assert: Persisted overrides must replace role defaults.
                UserAccount verified = Assert.IsType<UserAccount>(account);

                Assert.Equal(role, verified.Role);
                Assert.Equal(
                    isAllowed,
                    verified.HasPermission(Permission.PublishGame));
        }




        [Theory]
        [InlineData("Correct123!", true)]
        [InlineData("Incorrect123!", false)]
        public async Task VerifyAsync_ChecksPasswordUsingIdentity(
            string suppliedPassword,
            bool expectedValid)
        {
                // Arrange: An isolated SQLite database for each test.
                await using SqliteConnection connection =
                    new("Data Source=:memory:");

                await connection.OpenAsync(
                    TestContext.Current.CancellationToken);

                ServiceCollection services = new();

                services.AddLogging();

                services.AddDbContext<AuthDbContext>(
                    options => options.UseSqlite(connection));

                services.AddIdentityCore<AuthIdentityUser>()
                    .AddEntityFrameworkStores<AuthDbContext>();

                services.AddScoped<
                    IAccountCredentialsVerifier,
                    IdentityAccountCredentialsVerifier>();

                await using ServiceProvider provider =
                    services.BuildServiceProvider();

                using IServiceScope scope = provider.CreateScope();

                AuthDbContext dbContext =
                    scope.ServiceProvider.GetRequiredService<AuthDbContext>();

                await dbContext.Database.EnsureCreatedAsync(
                    TestContext.Current.CancellationToken);

                UserManager<AuthIdentityUser> userManager =
                    scope.ServiceProvider
                        .GetRequiredService<UserManager<AuthIdentityUser>>();

                AuthIdentityUser identityUser = new()
                {
                        Id = Guid.NewGuid(),
                        UserName = "staff",
                        Role = RoleProfile.Staff,
                        IsActive = true
                };

                // Identity hashes and persists the password.
                IdentityResult creation = await userManager.CreateAsync(
                    identityUser,
                    "Correct123!");

                Assert.True(
                    creation.Succeeded,
                    string.Join("; ", creation.Errors.Select(
                        error => error.Description)));

                IAccountCredentialsVerifier verifier =
                    scope.ServiceProvider
                        .GetRequiredService<IAccountCredentialsVerifier>();

                // Act
                UserAccount? account = await verifier.VerifyAsync(
                    username: "staff",
                    password: suppliedPassword,
                    cancellationToken: TestContext.Current.CancellationToken);

                // Assert
                if (expectedValid)
                {
                        UserAccount verified = Assert.IsType<UserAccount>(account);

                        Assert.Equal(identityUser.Id, verified.Id.Value);
                        Assert.Equal(RoleProfile.Staff, verified.Role);
                        Assert.True(verified.IsActive);
                }
                else
                {
                        Assert.Null(account);
                }
        }

}

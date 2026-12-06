using AuthService.Application.Accounts;
using AuthService.Domain.Authorization;
using AuthService.Domain.Entities;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AuthService.Infrastructure.Tests.Identity;

public sealed class IdentityUserAccountListReaderTests
{
        [Fact]
        public async Task ListReturnsEmptyCollectionWhenNoAccountsExistAsync()
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

                await connection.OpenAsync(cancellationToken);

                await using AuthDbContext dbContext =
                        await CreateContextAsync(
                                connection: connection,
                                cancellationToken: cancellationToken);

                IUserAccountListReader reader =
                        new IdentityUserAccountReader(dbContext);

                // Act
                IReadOnlyList<UserAccount> accounts =
                        await reader.ListAsync(cancellationToken);

                // Assert
                Assert.Empty(collection: accounts);
        }


        [Fact]
        public async Task ListPreservesAccountStateAndPermissionsAsync()
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

                await connection.OpenAsync(cancellationToken);

                await using AuthDbContext dbContext =
                        await CreateContextAsync(
                                connection: connection,
                                cancellationToken: cancellationToken);

                Guid staffId = Guid.NewGuid();

                AuthIdentityUser staff = new()
                {
                        Id = staffId,
                        UserName = "AlphaStaff",
                        NormalizedUserName = "ALPHASTAFF",
                        Role = RoleProfile.Staff,
                        IsActive = true,
                        PermissionOverrides =
                        [
                                new AuthPermissionOverride
                                {
                                        UserId = staffId,
                                        Permission = Permission.DeleteGame,
                                        IsAllowed = false
                                }
                        ]
                };

                AuthIdentityUser inactiveStaff = new()
                {
                        Id = Guid.NewGuid(),
                        UserName = "ZuluStaff",
                        NormalizedUserName = "ZULUSTAFF",
                        Role = RoleProfile.LimitedStaff,
                        IsActive = false
                };

                dbContext.Users.AddRange(inactiveStaff, staff);

                await dbContext.SaveChangesAsync(cancellationToken);

                // Prevent tracked entities from hiding loading errors.
                dbContext.ChangeTracker.Clear();

                IUserAccountListReader reader =
                        new IdentityUserAccountReader(dbContext);

                // Act
                IReadOnlyList<UserAccount> accounts =
                        await reader.ListAsync(cancellationToken);

                // Assert
                Assert.Equal(expected: 2, actual: accounts.Count);

                Assert.Equal(
                        expected: "AlphaStaff",
                        actual: accounts[0].Username.Value);

                Assert.True(condition: accounts[0].IsActive);

                Assert.Single(collection: accounts[0].PermissionOverrides);

                Assert.False(condition: accounts[0].HasPermission(
                        permission: Permission.DeleteGame));

                Assert.Equal(
                        expected: "ZuluStaff",
                        actual: accounts[1].Username.Value);

                Assert.False(condition: accounts[1].IsActive);

                // Read-only queries must not track loaded entities.
                Assert.Empty(collection: dbContext.ChangeTracker.Entries());
        }


        private static async Task<AuthDbContext> CreateContextAsync(
                SqliteConnection connection,
                CancellationToken cancellationToken)
        {
                DbContextOptions<AuthDbContext> options =
                        new DbContextOptionsBuilder<AuthDbContext>()
                                .UseSqlite(connection)
                                .Options;

                AuthDbContext dbContext = new(options);

                await dbContext.Database.EnsureCreatedAsync(
                        cancellationToken);

                return dbContext;
        }
}

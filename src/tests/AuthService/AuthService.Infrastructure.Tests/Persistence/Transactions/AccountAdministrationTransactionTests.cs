using AuthService.Application.Accounts;
using AuthService.Domain.Authorization;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Persistence.Transactions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AuthService.Infrastructure.Tests.Persistence.Transactions;

public sealed class AccountAdministrationTransactionTests
{
        private const int SQLITE_BUSY = 5;

        [Theory]
        [InlineData(AccountWriteStatus.Succeeded, 1)]
        [InlineData(AccountWriteStatus.Forbidden, 0)]
        [InlineData(AccountWriteStatus.LastFullyAuthorizedAccount, 0)]
        [InlineData(AccountWriteStatus.Conflict, 0)]
        public async Task TransactionCommitsOnlySuccessfulOperationsAsync(
                AccountWriteStatus status,
                int expectedCount)
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

                await connection.OpenAsync(cancellationToken);

                await using AuthDbContext dbContext =
                        CreateContext(connection);

                await dbContext.Database.EnsureCreatedAsync(
                        cancellationToken);

                AccountAdministrationTransaction sut = new(dbContext);

                // Act
                AccountWriteResult result = await sut.ExecuteAsync(
                        operation: async token =>
                        {
                                AddTestAccount(dbContext);

                                // Simulate persistence before the final outcome.
                                await dbContext.SaveChangesAsync(token);

                                return new AccountWriteResult(Status: status);
                        },
                        cancellationToken: cancellationToken);

                // Assert
                Assert.Equal(expected: status, actual: result.Status);

                Assert.Empty(collection: dbContext.ChangeTracker.Entries());

                int actualCount = await dbContext.Users.CountAsync(
                        cancellationToken);

                Assert.Equal(
                        expected: expectedCount,
                        actual: actualCount);
        }


        [Fact]
        public async Task ExceptionRollsBackPersistedChangesAsync()
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

                await connection.OpenAsync(cancellationToken);

                await using AuthDbContext dbContext =
                        CreateContext(connection);

                await dbContext.Database.EnsureCreatedAsync(
                        cancellationToken);

                AccountAdministrationTransaction sut = new(dbContext);

                // Act & Assert
                await Assert.ThrowsAsync<InvalidOperationException>(
                        testCode: () => sut.ExecuteAsync(
                                operation: async token =>
                                {
                                        AddTestAccount(dbContext);

                                        await dbContext.SaveChangesAsync(token);

                                        // Simulate failure after database writes.
                                        throw new InvalidOperationException(
                                                message: "Simulated failure.");
                                },
                                cancellationToken: cancellationToken));

                Assert.Empty(collection: dbContext.ChangeTracker.Entries());

                Assert.False(condition: await dbContext.Users.AnyAsync(
                        cancellationToken));
        }


        [Fact]
        public async Task ConcurrentTransactionCannotEnterWhileWriteLockIsHeldAsync()
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                string databasePath = Path.Combine(
                        Path.GetTempPath(),
                        $"auth-transaction-{Guid.NewGuid():N}.db");

                string connectionString = new SqliteConnectionStringBuilder
                {
                        DataSource = databasePath,
                        Pooling = false,
                        DefaultTimeout = 1
                }.ToString();

                try
                {
                        await using SqliteConnection firstConnection =
                                new(connectionString);

                        await using SqliteConnection secondConnection =
                                new(connectionString);

                        await firstConnection.OpenAsync(cancellationToken);

                        await using AuthDbContext firstContext =
                                CreateContext(firstConnection);

                        await firstContext.Database.EnsureCreatedAsync(
                                cancellationToken);

                        await secondConnection.OpenAsync(cancellationToken);

                        await using AuthDbContext secondContext =
                                CreateContext(secondConnection);

                        AccountAdministrationTransaction firstTransaction =
                                new(firstContext);

                        AccountAdministrationTransaction secondTransaction =
                                new(secondContext);

                        bool secondOperationEntered = false;

                        // Act: Hold the first transaction open.
                        AccountWriteResult result =
                                await firstTransaction.ExecuteAsync(
                                        operation: async token =>
                                        {
                                                SqliteException exception =
                                                        await Assert.ThrowsAsync<SqliteException>(
                                                                testCode: () =>
                                                                        secondTransaction.ExecuteAsync(
                                                                                operation: _ =>
                                                                                {
                                                                                        secondOperationEntered = true;

                                                                                        return Task.FromResult(
                                                                                                new AccountWriteResult(
                                                                                                        Status: AccountWriteStatus.Succeeded));
                                                                                },
                                                                                cancellationToken: token));

                                                // The second operation must not
                                                // reach authorization or validation.
                                                Assert.Equal(
                                                        expected: SQLITE_BUSY,
                                                        actual: exception.SqliteErrorCode);

                                                Assert.False(
                                                        condition: secondOperationEntered);

                                                AddTestAccount(firstContext);

                                                return new AccountWriteResult(
                                                        Status: AccountWriteStatus.Succeeded);
                                        },
                                        cancellationToken: cancellationToken);

                        // Assert
                        Assert.Equal(
                                expected: AccountWriteStatus.Succeeded,
                                actual: result.Status);

                        // A new transaction must see the committed state.
                        await secondTransaction.ExecuteAsync(
                                operation: async token =>
                                {
                                        Assert.Equal(
                                                expected: 1,
                                                actual: await secondContext.Users.CountAsync(token));

                                        return new AccountWriteResult(
                                                Status: AccountWriteStatus.Succeeded);
                                },
                                cancellationToken: cancellationToken);
                }
                finally
                {
                        // Remove the isolated test database.
                        File.Delete(databasePath);
                }
        }


        private static AuthDbContext CreateContext(
                SqliteConnection connection)
        {
                DbContextOptions<AuthDbContext> options =
                        new DbContextOptionsBuilder<AuthDbContext>()
                                .UseSqlite(connection)
                                .Options;

                return new AuthDbContext(options);
        }


        private static void AddTestAccount(AuthDbContext dbContext)
        {
                dbContext.Users.Add(
                        new AuthIdentityUser
                        {
                                Id = Guid.NewGuid(),
                                UserName = "TransactionTest",
                                NormalizedUserName = "TRANSACTIONTEST",
                                Role = RoleProfile.Administrator,
                                IsActive = true
                        });
        }
}

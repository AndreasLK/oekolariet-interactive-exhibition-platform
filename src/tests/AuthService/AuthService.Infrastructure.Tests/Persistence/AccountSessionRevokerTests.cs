using AuthService.Application.Accounts;
using AuthService.Application.Sessions;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Identity;
using AuthService.Infrastructure.Persistence;
using AuthService.Infrastructure.Persistence.Repositories;
using AuthService.Infrastructure.Persistence.Transactions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AuthService.Infrastructure.Tests.Persistence;

public sealed class AccountSessionRevokerTests
{
        private static readonly DateTimeOffset NOW_UTC = new(
                year: 2026,
                month: 12,
                day: 6,
                hour: 12,
                minute: 0,
                second: 0,
                offset: TimeSpan.Zero);


        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task RevocationRespectsAccountAndTransactionBoundariesAsync(
                bool commit)
        {
                // Arrange
                CancellationToken cancellationToken =
                        TestContext.Current.CancellationToken;

                await using SqliteConnection connection =
                        new("Data Source=:memory:");

                await connection.OpenAsync(cancellationToken);

                DbContextOptions<AuthDbContext> options =
                        new DbContextOptionsBuilder<AuthDbContext>()
                                .UseSqlite(connection)
                                .Options;

                await using AuthDbContext dbContext = new(options);

                await dbContext.Database.EnsureCreatedAsync(
                        cancellationToken);

                UserId targetId = UserId.CreateNew();
                UserId otherId = UserId.CreateNew();

                dbContext.Users.AddRange(
                        new AuthIdentityUser
                        {
                                Id = targetId.Value,
                                UserName = "TargetStaff"
                        },
                        new AuthIdentityUser
                        {
                                Id = otherId.Value,
                                UserName = "OtherStaff"
                        });

                await dbContext.SaveChangesAsync(cancellationToken);

                AuthSession first = CreateSession(
                        userId: targetId,
                        hashDigit: 'A');

                AuthSession second = CreateSession(
                        userId: targetId,
                        hashDigit: 'B');

                AuthSession other = CreateSession(
                        userId: otherId,
                        hashDigit: 'C');

                AuthSession previouslyRevoked = CreateSession(
                        userId: targetId,
                        hashDigit: 'D');

                previouslyRevoked.Revoke(
                        nowUtc: NOW_UTC.AddMinutes(-1));

                AuthSessionRepository repository = new(dbContext);

                foreach (AuthSession session in
                        new[] { first, second, other, previouslyRevoked })
                {
                        await repository.AddAsync(
                                session: session,
                                cancellationToken: cancellationToken);
                }

                dbContext.ChangeTracker.Clear();

                var originalVersions = await dbContext.AuthSessions
                        .AsNoTracking()
                        .ToDictionaryAsync(
                                keySelector: session => session.Id,
                                elementSelector: session => session.Version,
                                cancellationToken: cancellationToken);

                AccountSessionRevoker sut = new(
                        dbContext: dbContext,
                        timeProvider: new FixedTimeProvider());

                AccountAdministrationTransaction transaction =
                        new(dbContext);

                // Act
                await transaction.ExecuteAsync(
                        operation: async token =>
                        {
                                await sut.RevokeAllAsync(
                                        accountId: targetId,
                                        cancellationToken: token);

                                // Force database writes to verify real rollback.
                                await dbContext.SaveChangesAsync(token);

                                return new AccountWriteResult(
                                        Status: commit
                                                ? AccountWriteStatus.Succeeded
                                                : AccountWriteStatus.Conflict);
                        },
                        cancellationToken: cancellationToken);

                // Assert
                var records = await dbContext.AuthSessions
                        .AsNoTracking()
                        .ToDictionaryAsync(
                                keySelector: session => session.Id,
                                cancellationToken: cancellationToken);

                foreach (AuthSession session in new[] { first, second })
                {
                        var record = records[session.Id.Value];

                        Assert.Equal(
                                expected: commit ? NOW_UTC.UtcDateTime : (DateTime?)null,
                                actual: record.RevokedAtUtc);

                        // Stale refresh requests must not overwrite revocation.
                        Assert.Equal(
                                expected: commit,
                                actual: record.Version
                                        != originalVersions[record.Id]);
                }

                Assert.Null(records[other.Id.Value].RevokedAtUtc);

                Assert.Equal(
                        expected: originalVersions[other.Id.Value],
                        actual: records[other.Id.Value].Version);

                // Preserve existing revocation history.
                Assert.Equal(
                        expected: previouslyRevoked.RevokedAtUtc?.UtcDateTime,
                        actual: records[previouslyRevoked.Id.Value].RevokedAtUtc);

                Assert.Equal(
                        expected: originalVersions[previouslyRevoked.Id.Value],
                        actual: records[previouslyRevoked.Id.Value].Version);

                Assert.Equal(expected: 4, actual: records.Count);
        }


        private static AuthSession CreateSession(
                UserId userId,
                char hashDigit)
        {
                DateTimeOffset createdAtUtc = NOW_UTC.AddMinutes(-5);

                AuthSession session = AuthSession.Create(
                        id: AuthSessionId.CreateNew(),
                        userId: userId,
                        nowUtc: createdAtUtc,
                        idleTimeout: TimeSpan.FromMinutes(30),
                        absoluteTimeout: TimeSpan.FromHours(3));

                session.RegisterInitialRefreshToken(
                        tokenHash: RefreshTokenHash.FromHex(
                                value: new string(c: hashDigit, count: 64)),
                        nowUtc: createdAtUtc);

                return session;
        }


        private sealed class FixedTimeProvider : TimeProvider
        {
                public override DateTimeOffset GetUtcNow()
                {
                        return NOW_UTC;
                }
        }
}

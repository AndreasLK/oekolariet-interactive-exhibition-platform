using AuthService.Application.Accounts;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Persistence.Repositories;

public sealed class AccountSessionRevoker : IAccountSessionRevoker
{
        private readonly AuthDbContext _dbContext;
        private readonly TimeProvider _timeProvider;

        public AccountSessionRevoker(
                AuthDbContext dbContext,
                TimeProvider timeProvider)
        {
                this._dbContext = dbContext;
                this._timeProvider = timeProvider;
        }


        public async Task RevokeAllAsync(
                UserId accountId,
                CancellationToken cancellationToken = default)
        {
                // Revocation must share the account administration transaction.
                if (this._dbContext.Database.CurrentTransaction is null)
                {
                        throw new InvalidOperationException(
                                message: "Session revocation requires a transaction.");
                }

                List<AuthSessionRecord> records =
                        await this._dbContext.AuthSessions
                                .Include(session => session.ConsumedRefreshTokens)
                                .Where(session =>
                                        session.UserId == accountId.Value
                                        && session.RevokedAtUtc == null)
                                .ToListAsync(
                                        cancellationToken: cancellationToken);

                DateTimeOffset nowUtc =
                        this._timeProvider.GetUtcNow();

                foreach (AuthSessionRecord record in records)
                {
                        AuthSession session =
                                AuthSessionRecordMapper.ToDomain(
                                        record: record);

                        // Domain owns permanent session revocation.
                        session.Revoke(nowUtc: nowUtc);

                        AuthSessionRecordMapper.ApplyToExistingRecord(
                                session: session,
                                record: record);

                        // Prevent concurrent refresh requests from restoring
                        // a session using an outdated version.
                        record.Version = Guid.NewGuid();
                }

                // The enclosing transaction persists all changes atomically.
        }
}

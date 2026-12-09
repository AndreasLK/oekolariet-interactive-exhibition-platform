using AuthService.Application.Sessions;
using AuthService.Domain.Entities;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Persistence.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Persistence.Repositories;

public sealed class AuthSessionRepository : IAuthSessionRepository
{
        private const int SQLITE_CONSTRAINT_PRIMARYKEY = 1555;
        private const int SQLITE_CONSTRAINT_UNIQUE = 2067;

        private readonly AuthDbContext _dbContext;

        public AuthSessionRepository(AuthDbContext dbContext)
        {
                this._dbContext = dbContext;
        }


        public async Task<VersionedAuthSession?> FindByIdAsync(
                AuthSessionId sessionId,
                CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(argument: sessionId);

                // Include token history so Domain can detect previously used tokens.
                AuthSessionRecord? record = await this._dbContext.AuthSessions
                        .AsNoTracking()
                        .Include(session => session.ConsumedRefreshTokens)
                        .SingleOrDefaultAsync(
                                predicate: session => session.Id == sessionId.Value,
                                cancellationToken: cancellationToken);

                return record is null
                        ? null
                        : new VersionedAuthSession(
                                Session: AuthSessionRecordMapper.ToDomain(record),
                                Version: record.Version);
        }


        public async Task<VersionedAuthSession?> FindByRefreshTokenHashAsync(
                RefreshTokenHash tokenHash,
                CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(argument: tokenHash);

                // Search both current and consumed hashes to identify token replay.
                AuthSessionRecord? record = await this._dbContext.AuthSessions
                        .AsNoTracking()
                        .Include(session => session.ConsumedRefreshTokens)
                        .SingleOrDefaultAsync(
                                predicate: session =>
                                        session.CurrentRefreshTokenHash == tokenHash.Value
                                        || session.ConsumedRefreshTokens.Any(
                                                token => token.TokenHash == tokenHash.Value),
                                cancellationToken: cancellationToken);

                return record is null
                        ? null
                        : new VersionedAuthSession(
                                Session: AuthSessionRecordMapper.ToDomain(record),
                                Version: record.Version);
        }


        public async Task AddAsync(
                AuthSession session,
                CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(argument: session);

                AuthSessionRecord record =
                        AuthSessionRecordMapper.ToNewRecord(session: session);

                await this._dbContext.AuthSessions.AddAsync(
                        entity: record,
                        cancellationToken: cancellationToken);

                await this._dbContext.SaveChangesAsync(
                        cancellationToken: cancellationToken);
        }


        public async Task UpdateAsync(
                VersionedAuthSession session,
                CancellationToken cancellationToken = default)
        {
                ArgumentNullException.ThrowIfNull(argument: session);

                AuthSessionRecord? record = await this._dbContext.AuthSessions
                        .Include(item => item.ConsumedRefreshTokens)
                        .SingleOrDefaultAsync(
                                predicate: item => item.Id == session.Session.Id.Value,
                                cancellationToken: cancellationToken);

                // Reject missing sessions and stale versions before mapping.
                if (record is null || record.Version != session.Version)
                {
                        this.DetachSessionRecords(
                                sessionId: session.Session.Id.Value);

                        throw new AuthSessionConcurrencyException(
                                message: "Authentication session has changed or no longer exists.");
                }

                AuthSessionRecordMapper.ApplyToExistingRecord(
                        session: session.Session,
                        record: record);

                // Optimistic concurrency: Protect against changes after loading.
                this._dbContext.Entry(record)
                        .Property(item => item.Version)
                        .OriginalValue = session.Version;

                record.Version = Guid.NewGuid();

                try
                {
                        // Persist session changes and token history atomically.
                        await this._dbContext.SaveChangesAsync(
                                cancellationToken: cancellationToken);
                }
                catch (DbUpdateConcurrencyException exception)
                {
                        // Recovery: Discard stale tracked state before reloading.
                        this.DetachSessionRecords(
                                sessionId: session.Session.Id.Value);

                        // DIP: Keep EF Core exceptions outside Application.
                        throw new AuthSessionConcurrencyException(
                                message: "Authentication session was modified concurrently.",
                                innerException: exception);
                }
                catch (DbUpdateException exception)
                        when (IsUniqueConstraintViolation(exception))
                {
                        // SQLite may reject duplicate token history before
                        // EF Core detects the stale session version.
                        bool concurrentConsumption =
                                await this.IsConcurrentTokenConsumptionAsync(
                                        attemptedSession: session,
                                        exception: exception,
                                        cancellationToken: cancellationToken);

                        if (!concurrentConsumption)
                        {
                                // Preserve unrelated database errors.
                                throw;
                        }

                        throw new AuthSessionConcurrencyException(
                                message: "Refresh token was consumed concurrently.",
                                innerException: exception);
                }
        }


        private static bool IsUniqueConstraintViolation(
                DbUpdateException exception)
        {
                // Use provider-specific error codes instead of parsing messages.
                return exception.InnerException is SqliteException
                {
                        SqliteExtendedErrorCode:
                                SQLITE_CONSTRAINT_PRIMARYKEY
                                or SQLITE_CONSTRAINT_UNIQUE
                };
        }


        private async Task<bool> IsConcurrentTokenConsumptionAsync(
                VersionedAuthSession attemptedSession,
                DbUpdateException exception,
                CancellationToken cancellationToken)
        {
                // Identify conflicting token records belonging to this session.
                string[] conflictingHashes = exception.Entries
                        .Select(entry => entry.Entity)
                        .OfType<ConsumedRefreshTokenRecord>()
                        .Where(token =>
                                token.AuthSessionId
                                == attemptedSession.Session.Id.Value)
                        .Select(token => token.TokenHash)
                        .ToArray();

                // Discard failed changes before querying persisted state.
                this.DetachSessionRecords(
                        sessionId: attemptedSession.Session.Id.Value);

                if (conflictingHashes.Length == 0)
                {
                        return false;
                }

                VersionedAuthSession? persistedSession =
                        await this.FindByIdAsync(
                                sessionId: attemptedSession.Session.Id,
                                cancellationToken: cancellationToken);

                // A constraint violation alone does not establish concurrency.
                if (persistedSession is null
                        || persistedSession.Version == attemptedSession.Version)
                {
                        return false;
                }

                // Confirm that another request consumed the same token
                // within the same authentication session.
                return conflictingHashes.Any(hash =>
                        persistedSession.Session.IsKnownConsumedRefreshToken(
                                tokenHash: RefreshTokenHash.FromHex(value: hash)));
        }


        private void DetachSessionRecords(Guid sessionId)
        {
                // Remove tracked token history, including uncommitted changes.
                var tokenEntries = this._dbContext.ChangeTracker
                        .Entries<ConsumedRefreshTokenRecord>()
                        .Where(predicate: entry =>
                                entry.Entity.AuthSessionId == sessionId)
                        .ToArray();

                foreach (var entry in tokenEntries)
                {
                        entry.State = EntityState.Detached;
                }

                // Detach the stale session so EF Core can reload persisted state.
                var sessionEntries = this._dbContext.ChangeTracker
                        .Entries<AuthSessionRecord>()
                        .Where(predicate: entry =>
                                entry.Entity.Id == sessionId)
                        .ToArray();

                foreach (var entry in sessionEntries)
                {
                        entry.State = EntityState.Detached;
                }
        }
}

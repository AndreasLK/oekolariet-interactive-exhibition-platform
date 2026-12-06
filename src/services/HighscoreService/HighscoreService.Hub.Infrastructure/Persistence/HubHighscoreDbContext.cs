using HighscoreService.Application.Common;
using HighscoreService.Domain.Common;
using HighscoreService.Domain.Entities;
using HighscoreService.Hub.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace HighscoreService.Hub.Infrastructure.Persistence
{
        /// <summary>
        /// SQL Server database context for the central Highscore Hub service.
        /// </summary>
        /// <param name="options">EF Core context options.</param>
        public sealed class HubHighscoreDbContext(DbContextOptions<HubHighscoreDbContext> options) : DbContext(options)
        {
                /// <summary>
                /// Database sequence name used for monotonic Hub sync sequence allocation.
                /// </summary>
                public const string SYNC_SEQUENCE_NAME = "HighscoreSyncSequence";

                /// <summary>
                /// Gets the recorded highscore entries.
                /// </summary>
                public DbSet<HighscoreEntity> Highscores => this.Set<HighscoreEntity>();

                /// <summary>
                /// Gets the deleted-game tombstones.
                /// </summary>
                public DbSet<GameDeletionTombstone> GameDeletionTombstones => this.Set<GameDeletionTombstone>();

                /// <summary>
                /// Gets the enrolled exhibition screen registrations.
                /// </summary>
                public DbSet<ScreenRegistration> ScreenRegistrations => this.Set<ScreenRegistration>();

                /// <inheritdoc />
                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                        base.OnModelCreating(modelBuilder);

                        modelBuilder.HasSequence<long>(SYNC_SEQUENCE_NAME)
                                .StartsAt(1)
                                .IncrementsBy(1);

                        modelBuilder.Entity<HighscoreEntity>(entity =>
                        {
                                entity.ToTable("Highscores");
                                entity.HasKey(e => e.Id);
                                entity.Property(e => e.Id).ValueGeneratedNever();
                                entity.Property(e => e.Name).HasMaxLength(DomainConstants.MAX_PLAYER_NAME_LENGTH);
                                entity.Property(e => e.SenderMacAddress).HasMaxLength(DomainConstants.MAC_ADDRESS_LENGTH).IsRequired();
                                entity.Property(e => e.ItemThrows)
                                        .HasColumnName("ItemThrowsJson")
                                        .IsRequired(false)
                                        .HasConversion(
                                                convertToProviderExpression: v => HighscoreItemThrowCodec.Serialize(v),
                                                convertFromProviderExpression: json => HighscoreItemThrowCodec.Deserialize(json))
                                        .Metadata.SetValueComparer(new ValueComparer<IReadOnlyList<HighscoreItemThrow>>(
                                                equalsExpression: (left, right) => HighscoreItemThrowCodec.AreEqual(left, right),
                                                hashCodeExpression: v => HighscoreItemThrowCodec.ComputeHashCode(v),
                                                snapshotExpression: v => HighscoreItemThrowCodec.Snapshot(v)));
                                entity.HasIndex(e => new { e.GameId, e.IsDeleted, e.PlayedAtUtc, e.Score });
                                entity.HasIndex(e => e.SyncSequence);
                        });

                        modelBuilder.Entity<GameDeletionTombstone>(entity =>
                        {
                                entity.ToTable("GameDeletionTombstones");
                                entity.HasKey(t => t.GameId);
                                entity.Property(t => t.GameId).ValueGeneratedNever();
                                entity.HasIndex(t => t.SyncSequence);
                        });

                        modelBuilder.ApplyConfiguration(new ScreenRegistrationConfiguration());
                }

                /// <summary>
                /// Applies idempotent schema upgrades for existing SQL Server databases initialized via <c>EnsureCreatedAsync</c>.
                /// </summary>
                /// <remarks>
                /// NON-STANDARD DECISION: Runs explicit <c>COL_LENGTH</c> + <c>ALTER TABLE</c> DDL instead of EF Core Migrations.
                /// Gain: Preserves existing Docker SQL volumes while keeping zero-touch <c>EnsureCreatedAsync</c> startup.
                /// Loss: Future schema changes must also be added here idempotently until migrations are adopted.
                /// </remarks>
                /// <param name="cancellationToken">Cancellation token.</param>
                public async Task EnsureSchemaUpgradesAsync(CancellationToken cancellationToken)
                {
                        if (!this.Database.IsSqlServer())
                        {
                                return;
                        }

                        // Add ItemThrowsJson only when missing so existing Hub volumes upgrade safely without migrations.
                        const string UPGRADE_SQL =
                                "IF COL_LENGTH('Highscores', 'ItemThrowsJson') IS NULL " +
                                "ALTER TABLE [Highscores] ADD [ItemThrowsJson] nvarchar(max) NULL;";
                        await this.Database.ExecuteSqlRawAsync(sql: UPGRADE_SQL, cancellationToken: cancellationToken);
                }

                /// <summary>
                /// Allocates the next monotonic <c>SyncSequence</c> from SQL Server (or in-memory fallback for relational/test providers).
                /// </summary>
                /// <param name="cancellationToken">Cancellation token.</param>
                /// <returns>The next positive sequence number.</returns>
                public async Task<long> AllocateNextSyncSequenceAsync(CancellationToken cancellationToken)
                {
                        if (this.Database.IsSqlServer())
                        {
                                // Use ToListAsync() instead of SingleAsync() because EF Core wraps SingleAsync() in a
                                // subquery (SELECT TOP(2) FROM (...)), which SQL Server rejects for NEXT VALUE FOR.
                                List<long> values = await this.Database
                                        .SqlQueryRaw<long>($"SELECT NEXT VALUE FOR {SYNC_SEQUENCE_NAME} AS [Value]")
                                        .ToListAsync(cancellationToken);

                                return values[0];
                        }

                        long? maxScoreSeq = await this.Highscores.MaxAsync(e => (long?)e.SyncSequence, cancellationToken);
                        long? maxTombstoneSeq = await this.GameDeletionTombstones.MaxAsync(t => (long?)t.SyncSequence, cancellationToken);
                        long trackedMaxScoreSeq = this.ChangeTracker.Entries<HighscoreEntity>()
                                .Select(e => e.Entity.SyncSequence)
                                .DefaultIfEmpty(0)
                                .Max();
                        long trackedMaxTombstoneSeq = this.ChangeTracker.Entries<GameDeletionTombstone>()
                                .Select(e => e.Entity.SyncSequence)
                                .DefaultIfEmpty(0)
                                .Max();

                        long dbMax = Math.Max(maxScoreSeq ?? 0, maxTombstoneSeq ?? 0);
                        long trackedMax = Math.Max(trackedMaxScoreSeq, trackedMaxTombstoneSeq);
                        return Math.Max(dbMax, trackedMax) + 1;
                }
        }
}


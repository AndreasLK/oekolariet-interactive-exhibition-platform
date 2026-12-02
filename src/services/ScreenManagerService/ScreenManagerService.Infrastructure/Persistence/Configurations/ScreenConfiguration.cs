using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScreenManagerService.Domain.Common;
using ScreenManagerService.Domain.Entities;

namespace ScreenManagerService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures EF Core SQL Server table mapping, owned <see cref="Domain.ValueObjects.ScreenSpecs"/> columns,
/// uniqueness constraints, and presence-sweep indexes for <see cref="Screen"/>.
/// </summary>
/// <remarks>
/// Non-standard relational mapping: Flattens the <see cref="Domain.ValueObjects.ScreenSpecs"/> value object directly
/// into the <c>Screens</c> table via <c>OwnsOne</c> instead of storing it in a separate <c>ScreenSpecs</c> table.
/// <para>
/// What we gain (Pros): Every heartbeat update (<c>ScreenRepository.RecordHeartbeatAsync</c>) mutates a single row
/// without multi-table joins or distributed updates.
/// What we lose (Cons): Adding new spec properties requires altering columns on the primary <c>Screens</c> table.
/// </para>
/// </remarks>
public sealed class ScreenConfiguration : IEntityTypeConfiguration<Screen>
{
        /// <summary>
        /// Configures table columns, owned <see cref="Domain.ValueObjects.ScreenSpecs"/> flattening, and unique/presence indexes.
        /// </summary>
        /// <param name="builder">The EF Core entity type builder for <see cref="Screen"/>.</param>
        public void Configure(EntityTypeBuilder<Screen> builder)
        {
                builder.ToTable(name: PersistenceConstants.SCREENS_TABLE_NAME);
                builder.HasKey(keyExpression: x => x.ScreenId);

                // ScreenId is assigned by the domain factory so enrollment retries and logs know the ID prior to SaveChanges.
                builder.Property(propertyExpression: x => x.ScreenId).ValueGeneratedNever();
                builder.Property(propertyExpression: x => x.NodeId).IsRequired().HasMaxLength(maxLength: DomainConstants.MAX_NODE_ID_LENGTH);
                // Canonical uppercase colon-delimited MAC format ("AA:BB:CC:DD:EE:FF", 17 chars).
                builder.Property(propertyExpression: x => x.MacAddress).HasMaxLength(maxLength: DomainConstants.MAC_ADDRESS_LENGTH);
                builder.Property(propertyExpression: x => x.Name).HasMaxLength(maxLength: DomainConstants.MAX_NAME_LENGTH);
                builder.Property(propertyExpression: x => x.Location).HasMaxLength(maxLength: DomainConstants.MAX_LOCATION_LENGTH);
                // Fixed 64-character lowercase SHA-256 hex digest produced by ScreenSecretHasher.
                builder.Property(propertyExpression: x => x.SecretHash).IsRequired().HasMaxLength(maxLength: DomainConstants.SECRET_HASH_HEX_LENGTH);

                // Store status enums as integers so presence sweeps and filtered queries remain compact and index-friendly.
                builder.Property(propertyExpression: x => x.RegistrationStatus).HasConversion<int>().IsRequired();
                builder.Property(propertyExpression: x => x.PresenceStatus).HasConversion<int>().IsRequired();

                // Default true ensures newly migrated or legacy screens remain dispatchable until they pulse busy mid-session.
                builder.Property(propertyExpression: x => x.CanAcceptChanges).IsRequired().HasDefaultValue(value: true);
                builder.Property(propertyExpression: x => x.ReadinessUpdatedAtUtc);
                builder.Property(propertyExpression: x => x.PublicIpAddress).HasMaxLength(maxLength: DomainConstants.MAX_IP_ADDRESS_LENGTH);
                builder.Property(propertyExpression: x => x.LocalIpAddress).HasMaxLength(maxLength: DomainConstants.MAX_IP_ADDRESS_LENGTH);
                builder.Property(propertyExpression: x => x.ReachableBaseUrl).HasMaxLength(maxLength: DomainConstants.MAX_BASE_URL_LENGTH);

                // Flatten ScreenSpecs columns directly into Screens (avoiding default "Specs_" prefixes) so
                // set-based ExecuteUpdateAsync heartbeats update specs in a single table row write.
                builder.OwnsOne(navigationExpression: x => x.Specs, buildAction: specs =>
                {
                        specs.Property(propertyExpression: s => s.ResolutionWidth).HasColumnName(name: "ResolutionWidth");
                        specs.Property(propertyExpression: s => s.ResolutionHeight).HasColumnName(name: "ResolutionHeight");
                        specs.Property(propertyExpression: s => s.Orientation).HasColumnName(name: "Orientation").HasMaxLength(maxLength: DomainConstants.MAX_ORIENTATION_LENGTH);
                        specs.Property(propertyExpression: s => s.OsInfo).HasColumnName(name: "OsInfo").HasMaxLength(maxLength: DomainConstants.MAX_OS_INFO_LENGTH);
                        specs.Property(propertyExpression: s => s.AppVersion).HasColumnName(name: "AppVersion").HasMaxLength(maxLength: DomainConstants.MAX_APP_VERSION_LENGTH);
                        specs.Property(propertyExpression: s => s.MetadataJson).HasColumnName(name: "SpecsMetadataJson").HasMaxLength(maxLength: DomainConstants.MAX_METADATA_JSON_LENGTH);
                });

                // Enforce one registration per logical NodeId; concurrent TryAddAsync races rely on SQL error 2601.
                builder.HasIndex(indexExpression: x => x.NodeId)
                        .IsUnique()
                        .HasDatabaseName(name: "IX_Screens_NodeId");

                // Filtered unique index allows multiple screens without a MAC address while enforcing uniqueness when present.
                builder.HasIndex(indexExpression: x => x.MacAddress)
                        .IsUnique()
                        .HasFilter(sql: "[MacAddress] IS NOT NULL")
                        .HasDatabaseName(name: "IX_Screens_MacAddress");

                // Supports ScreenHealthMonitorWorker offline sweeps filtering on PresenceStatus = Online and LastHeartbeatUtc < cutoff.
                builder.HasIndex(indexExpression: x => new { x.PresenceStatus, x.LastHeartbeatUtc })
                        .HasDatabaseName(name: "IX_Screens_PresenceStatus_LastHeartbeatUtc");
        }
}


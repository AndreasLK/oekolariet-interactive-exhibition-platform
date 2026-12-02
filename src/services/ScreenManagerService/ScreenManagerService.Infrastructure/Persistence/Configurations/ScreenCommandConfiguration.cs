using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScreenManagerService.Domain.Common;
using ScreenManagerService.Domain.Entities;

namespace ScreenManagerService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures EF Core SQL Server mapping, enum conversions, and queue-dispatch indexes for <see cref="ScreenCommand"/>.
/// </summary>
/// <remarks>
/// Shapes the <c>ScreenCommands</c> table to serve as a transactional SQL lease queue for off-LAN screens,
/// with a composite index aligned to heartbeat dispatch and acknowledgment predicates.
/// </remarks>
public sealed class ScreenCommandConfiguration : IEntityTypeConfiguration<ScreenCommand>
{
        /// <summary>
        /// Configures table mapping, column lengths, defaults, foreign key cascade behavior, and dispatch index.
        /// </summary>
        /// <param name="builder">The EF Core entity type builder for <see cref="ScreenCommand"/>.</param>
        public void Configure(EntityTypeBuilder<ScreenCommand> builder)
        {
                builder.ToTable(name: PersistenceConstants.SCREEN_COMMANDS_TABLE_NAME);
                builder.HasKey(keyExpression: x => x.CommandId);

                // CommandId is generated in the domain/application layer so X-Command-Id idempotency keys exist before persistence.
                builder.Property(propertyExpression: x => x.CommandId).ValueGeneratedNever();
                builder.Property(propertyExpression: x => x.ScreenId).IsRequired();
                builder.Property(propertyExpression: x => x.CommandType).IsRequired().HasMaxLength(maxLength: DomainConstants.MAX_COMMAND_TYPE_LENGTH);
                builder.Property(propertyExpression: x => x.HttpMethod).IsRequired().HasMaxLength(maxLength: DomainConstants.MAX_HTTP_METHOD_LENGTH);
                builder.Property(propertyExpression: x => x.TargetPath).IsRequired().HasMaxLength(maxLength: DomainConstants.MAX_TARGET_PATH_LENGTH);

                // Persist enum as int for compact storage and efficient equality predicates in SQL indexes.
                // Pros: 4-byte integer comparisons in IX_ScreenCommands_ScreenId_Status_CreatedAtUtc and compact row width.
                // Cons: Raw SQL inspections see numeric codes instead of enum names, and enum numeric values must remain stable.
                builder.Property(propertyExpression: x => x.Status).HasConversion<int>().IsRequired();

                // PayloadJson and HeadersJson intentionally omit HasMaxLength (mapping to SQL nvarchar(max)) so arbitrary
                // forwarded command payloads and headers are never silently truncated.
                // Database default false preserves non-forced queuing semantics for existing rows during schema migration.
                builder.Property(propertyExpression: x => x.IsForced).IsRequired().HasDefaultValue(value: false);
                builder.Property(propertyExpression: x => x.ResultMessage).HasMaxLength(maxLength: DomainConstants.MAX_RESULT_MESSAGE_LENGTH);

                // Cascade delete ensures queued commands do not linger if a screen is removed from the registry.
                builder.HasOne<Screen>()
                        .WithMany()
                        .HasForeignKey(foreignKeyExpression: x => x.ScreenId)
                        .OnDelete(deleteBehavior: DeleteBehavior.Cascade);

                // Supports ScreenCommandRepository.DispatchPendingAsync seeks scoped by ScreenId + Status, ordered by CreatedAtUtc.
                builder.HasIndex(indexExpression: x => new { x.ScreenId, x.Status, x.CreatedAtUtc })
                        .HasDatabaseName(name: "IX_ScreenCommands_ScreenId_Status_CreatedAtUtc");
        }
}


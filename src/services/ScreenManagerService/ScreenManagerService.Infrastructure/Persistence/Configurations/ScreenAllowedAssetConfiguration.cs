using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScreenManagerService.Domain.Entities;

namespace ScreenManagerService.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configures the EF Core SQL Server table mapping, composite primary key, and cascade foreign key for
/// <see cref="ScreenAllowedAsset"/>.
/// </summary>
/// <remarks>
/// Models a per-screen allowlist table (<c>ScreenAllowedAssets</c>) keyed by <c>(ScreenId, ImageId)</c> so screens
/// can only stream ContentService images explicitly granted by their active published layout or command history.
/// </remarks>
public sealed class ScreenAllowedAssetConfiguration : IEntityTypeConfiguration<ScreenAllowedAsset>
{
        /// <summary>
        /// Configures table name, composite primary key, required columns, and cascade deletion from <see cref="Screen"/>.
        /// </summary>
        /// <param name="builder">The EF Core entity type builder for <see cref="ScreenAllowedAsset"/>.</param>
        public void Configure(EntityTypeBuilder<ScreenAllowedAsset> builder)
        {
                // Composite primary key (ScreenId, ImageId) naturally enforces one allowlist entry per screen-image pair
                // and provides a clustered index prefix on ScreenId for fast per-screen replacement and IsAllowedAsync lookups.
                builder.ToTable(name: PersistenceConstants.SCREEN_ALLOWED_ASSETS_TABLE_NAME);
                builder.HasKey(keyExpression: x => new { x.ScreenId, x.ImageId });

                builder.Property(propertyExpression: x => x.ScreenId).IsRequired();
                builder.Property(propertyExpression: x => x.ImageId).IsRequired();
                builder.Property(propertyExpression: x => x.GrantedAtUtc).IsRequired();

                // Cascade delete cleans up orphaned asset grants automatically if a Screen record is ever deleted.
                // Omit a CLR collection navigation on Screen (WithMany() with no property) so loading a Screen aggregate
                // never accidentally materializes its asset allowlist.
                // Pros: Keeps Screen queries lean and decouples allowlist management into its own repository.
                // Cons: Navigating from Screen to its allowed assets requires querying ScreenAllowedAssets explicitly.
                builder.HasOne<Screen>()
                        .WithMany()
                        .HasForeignKey(foreignKeyExpression: x => x.ScreenId)
                        .OnDelete(deleteBehavior: DeleteBehavior.Cascade);
        }
}


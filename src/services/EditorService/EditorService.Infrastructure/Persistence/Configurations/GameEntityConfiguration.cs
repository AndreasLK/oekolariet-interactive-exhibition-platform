using EditorService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Infrastructure.Persistence.Configurations
{
        /// <summary>
        /// Tells EF Core how a game is stored in the database.
        /// </summary>
        public sealed class GameEntityConfiguration : IEntityTypeConfiguration<GameEntity>
        {
                /// <summary>
                /// Sets up the Games table.
                /// </summary>
                /// <param name="builder">The builder for the Games table.</param>
                public void Configure(EntityTypeBuilder<GameEntity> builder)
                {
                        // All games are stored in one table called "Games"
                        builder.ToTable(name: "Games");

                        // Id is the primary key
                        builder.HasKey(keyExpression: game => game.Id);

                        // If two people save the same game at the same time, the second one gets an error instead of overwriting
                        builder.Property(propertyExpression: game => game.ConcurrencyStamp).IsConcurrencyToken();

                        // The screen format is stored as text, e.g. "Portrait9x16", like the screen outcome
                        builder.Property(propertyExpression: game => game.ScreenFormat)
                                .HasConversion<string>()
                                .HasMaxLength(maxLength: 20);

                        // The edit lock is part of the game, so it is stored as extra columns in the Games table
                        builder.OwnsOne(navigationExpression: game => game.EditLock);

                        // The screens the game was sent to belong to the game and get their own table
                        builder.OwnsMany(navigationExpression: game => game.ScreenPublications, buildAction: publication =>
                        {
                                publication.ToTable(name: "ScreenPublications");
                                publication.HasKey(keyExpression: screenPublication => screenPublication.Id);

                                // The domain makes the id itself, so EF must not treat a new row as an existing one
                                publication.Property(propertyExpression: screenPublication => screenPublication.Id).ValueGeneratedNever();

                                // The column that points to the game is called GameId
                                publication.WithOwner().HasForeignKey(foreignKeyPropertyNames: "GameId");

                                // The outcome is stored as text, e.g. "Queued", so the table is easy to read
                                publication.Property(propertyExpression: screenPublication => screenPublication.Outcome)
                                        .HasConversion<string>()
                                        .HasMaxLength(maxLength: 20);

                                // A game has at most one row per screen; the domain updates the row when it sends again
                                publication.HasIndex(propertyNames: ["GameId", nameof(ScreenPublicationEntity.ScreenId)]).IsUnique();
                        });
                }
        }
}

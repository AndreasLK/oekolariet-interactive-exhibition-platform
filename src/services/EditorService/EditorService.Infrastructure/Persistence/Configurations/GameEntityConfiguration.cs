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

                        // The edit lock is part of the game, so it is stored as extra columns in the Games table
                        builder.OwnsOne(navigationExpression: game => game.EditLock);
                }
        }
}

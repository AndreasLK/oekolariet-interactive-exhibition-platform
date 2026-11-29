using EditorService.Domain.Entities.SortingGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Infrastructure.Persistence.Configurations
{
        /// <summary>
        /// Tells EF Core how the categories and items of a sorting game are stored.
        /// </summary>
        public sealed class SortingGameEntityConfiguration : IEntityTypeConfiguration<SortingGameEntity>
        {
                /// <summary>
                /// Sets up the CategoryReceivers and CategoryItems tables.
                /// </summary>
                /// <param name="builder">The builder for sorting games.</param>
                public void Configure(EntityTypeBuilder<SortingGameEntity> builder)
                {
                        // Categories belong to the game and get their own table
                        builder.OwnsMany(navigationExpression: game => game.CategoryReceivers, buildAction: receiver =>
                        {
                                receiver.ToTable(name: "CategoryReceivers");
                                receiver.HasKey(keyExpression: categoryReceiver => categoryReceiver.Id);

                                // The domain makes the id itself, so EF must not treat a new category as an existing one
                                receiver.Property(propertyExpression: categoryReceiver => categoryReceiver.Id).ValueGeneratedNever();

                                // Value objects are stored as columns in the same table, e.g. Position_X and Position_Y.
                                // IsRequired: a category always has a position and a size, so the columns cannot be NULL.
                                receiver.OwnsOne(navigationExpression: categoryReceiver => categoryReceiver.Position);
                                receiver.Navigation(navigationExpression: categoryReceiver => categoryReceiver.Position).IsRequired();

                                receiver.OwnsOne(navigationExpression: categoryReceiver => categoryReceiver.Scale);
                                receiver.Navigation(navigationExpression: categoryReceiver => categoryReceiver.Scale).IsRequired();
                        });

                        // Items belong to the game and get their own table
                        builder.OwnsMany(navigationExpression: game => game.CategoryItems, buildAction: item =>
                        {
                                item.ToTable(name: "CategoryItems");
                                item.HasKey(keyExpression: categoryItem => categoryItem.Id);
                                item.Property(propertyExpression: categoryItem => categoryItem.Id).ValueGeneratedNever();

                                // Value objects are stored as columns in the same table, e.g. SpawnArea_X and SpawnRate_Count.
                                item.OwnsOne(navigationExpression: categoryItem => categoryItem.Scale);
                                item.Navigation(navigationExpression: categoryItem => categoryItem.Scale).IsRequired();

                                item.OwnsOne(navigationExpression: categoryItem => categoryItem.SpawnArea);
                                item.Navigation(navigationExpression: categoryItem => categoryItem.SpawnArea).IsRequired();

                                item.OwnsOne(navigationExpression: categoryItem => categoryItem.SpawnRate);
                                item.Navigation(navigationExpression: categoryItem => categoryItem.SpawnRate).IsRequired();
                        });
                }
        }
}

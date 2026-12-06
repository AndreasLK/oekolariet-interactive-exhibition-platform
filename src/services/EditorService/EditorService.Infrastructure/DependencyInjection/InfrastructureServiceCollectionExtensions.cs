using EditorService.Application.Interfaces.Highscores;
using EditorService.Application.Interfaces.Publishing;
using EditorService.Application.Interfaces.Queries.Games;
using EditorService.Application.Interfaces.Queries.Screens;
using EditorService.Application.Interfaces.Queries.SortingGames;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Infrastructure.Highscores;
using EditorService.Infrastructure.Persistence;
using EditorService.Infrastructure.Publishing;
using EditorService.Infrastructure.Queries.Games;
using EditorService.Infrastructure.Queries.SortingGames;
using EditorService.Infrastructure.Repositories.Games;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScreenManagerService.Sdk;
using HighscoreService.Sdk;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Infrastructure.DependencyInjection
{
        /// <summary>
        /// Registers everything in the Infrastructure layer.
        /// </summary>
        public static class InfrastructureServiceCollectionExtensions
        {
                /// <summary>
                /// Adds the database and the repositories.
                /// </summary>
                /// <param name="services">The service collection from Program.cs.</param>
                /// <param name="connectionString">The connection string to the Editor database.</param>
                /// <param name="configuration">The configuration from Program.cs.</param>
                /// <returns>The same service collection, so calls can be chained.</returns>
                public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, IConfiguration configuration)
                {
                        // EF Core talks to SQL Server with this connection string.
                        services.AddDbContext<EditorDbContext>(optionsAction: options => options.UseSqlServer(connectionString: connectionString));

                        // When a handler asks for IGameRepository, it gets the EF Core version.
                        services.AddScoped<IGameRepository, GameRepository>();

                        // When the Api asks for IGameQueries, it gets the EF Core version.
                        services.AddScoped<IGameQueries, GameQueries>();

                        // When the Api asks for ISortingGameQueries, it gets the EF Core version.
                        services.AddScoped<ISortingGameQueries, SortingGameQueries>();

                        // ScreenManager's client reads "ScreenManagerClient" (address and secret key) from the settings.
                        services.AddScreenManagerClient(configuration: configuration);

                        // Publishing: the snapshot format, sending to screens and reading the screen list.
                        services.AddScoped<IGameSnapshotBuilder, SortingGameSnapshotBuilder>();
                        services.AddScoped<IScreenPublisher, HttpScreenPublisher>();
                        services.AddScoped<IScreenQueries, ScreenManagerScreenQueries>();

                        // HighscoreService's client. The address comes from "HighscoreServiceClient:BaseAddress" in the settings.
                        string highscoreAddress = configuration["HighscoreServiceClient:BaseAddress"]
                                ?? throw new InvalidOperationException(message: "HighscoreServiceClient:BaseAddress is missing in the settings.");
                        services.AddHighscoreServiceClient(baseAddress: new Uri(uriString: highscoreAddress))
                                .ConfigureHttpClient(configureClient: client => client.Timeout = TimeSpan.FromSeconds(10));

                        // Deleting a game also removes its highscores in HighscoreService.
                        services.AddScoped<IHighscoreCleaner, HighscoreServiceCleaner>();

                        // The statistics page gets its play numbers from HighscoreService.
                        services.AddScoped<IGameStatisticsSource, HighscoreServiceStatisticsSource>();

                        return services;
                }
        }
}

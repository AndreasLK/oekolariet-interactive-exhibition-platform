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
using HighscoreService.Sdk;
using HighscoreService.Sdk.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScreenManagerService.Sdk;
using EditorService.Infrastructure.Publishing.GameFrame;
using EditorService.Infrastructure.Publishing.GameFrame.Interfaces;
using ContentService.Sdk;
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
                /// <param name="configureScreenManagerClient">Optional HTTP pipeline configuration for the ScreenManager client.</param>
                /// <returns>The same service collection, so calls can be chained.</returns>
                public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString,
                        IConfiguration configuration, Action<IHttpClientBuilder>? configureScreenManagerClient = null)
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
                        IHttpClientBuilder screenManagerClient =
                                services.AddScreenManagerClient(configuration: configuration);

                        // Allow the composition root to configure authentication.
                        configureScreenManagerClient?.Invoke(screenManagerClient);

                        // The frame around every game. Each game type adds its own view builder; GameFrameBuilder picks it by GameType.
                        services.AddScoped<IGameViewBuilder, SortingGameViewBuilder>();
                        services.AddScoped<IGameSnapshotBuilder, GameFrameBuilder>();
                        // ContentService packs the screen document with the template and images. It reads "ContentService:BaseAddress".
                        services.AddContentServiceSdk(configuration: configuration);
                        services.AddScoped<IPublishBundleResolver, ContentServicePublishBundleResolver>();

                        services.AddScoped<IImageReferenceLookup, ContentServiceImageReferenceLookup>();

                        services.AddScoped<IScreenPublisher, HttpScreenPublisher>();
                        services.AddScoped<IScreenQueries, ScreenManagerScreenQueries>();

                        // HighscoreService's client. The address comes from "HighscoreServiceClient:BaseAddress" in the settings.
                        // The options version is used, because it picks the client's constructor itself
                        // (the short version cannot choose between the client's two constructors).
                        string highscoreAddress = configuration["HighscoreServiceClient:BaseAddress"]
                                ?? throw new InvalidOperationException(message: "HighscoreServiceClient:BaseAddress is missing in the settings.");
                        services.AddHighscoreServiceClient(
                                options: new HighscoreServiceClientOptions
                                {
                                        PrimaryBaseAddress = new Uri(uriString: highscoreAddress),
                                        HubTimeoutSeconds = 10,
                                        // EditorService' own key for HighscoreService. Empty until the open access is closed.
                                        // Kept in User Secrets or .env, never in appsettings.
                                        InternalApiKey = configuration["HighscoreServiceClient:InternalApiKey"]
                                });

                        // Deleting a game also removes its highscores in HighscoreService.
                        services.AddScoped<IHighscoreCleaner, HighscoreServiceCleaner>();

                        // The statistics page gets its play numbers from HighscoreService.
                        services.AddScoped<IGameStatisticsSource, HighscoreServiceStatisticsSource>();

                        return services;
                }
        }
}

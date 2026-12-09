namespace ScreenServer.Infrastructure.DependencyInjection;

using HighscoreService.Sdk;
using HighscoreService.Sdk.Client;
using Microsoft.Extensions.DependencyInjection;
using ScreenManagerService.Sdk;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Application.Options;
using ScreenServer.Infrastructure.Highscore;
using ScreenServer.Infrastructure.Packages;
using ScreenServer.Infrastructure.ScreenManager;

/// <summary>
/// Registers Screen Server Infrastructure persistence, HTTP failover clients, and background workers.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
        /// <summary>
        /// Adds Screen Server Infrastructure services, SDK clients, and hosted worker to the DI container.
        /// </summary>
        /// <param name="services">The target service collection.</param>
        /// <param name="options">Bound Screen Server options for proxy and failover endpoints.</param>
        /// <returns>The updated service collection.</returns>
        public static IServiceCollection AddScreenServerInfrastructure(
                this IServiceCollection services,
                ScreenServerOptions options)
        {
                ArgumentNullException.ThrowIfNull(argument: services);
                ArgumentNullException.ThrowIfNull(argument: options);

                // Register TimeProvider.System so HubConnectivityState cooldowns can be tested deterministically with FakeTimeProvider.
                services.AddSingleton(implementationInstance: TimeProvider.System);
                services.AddSingleton<IScreenIdentityStore, ScreenIdentityStore>();
                services.AddSingleton<IHubConnectivityState, HubConnectivityState>();
                services.AddTransient<HubConnectivityHandler>();
                services.AddTransient<ScreenTokenDelegatingHandler>();

                services.AddSingleton<IScreenAssetClient, ScreenAssetClient>();
                services.AddSingleton<PackageStagingWorkspace>();
                services.AddSingleton<ILocalPackageStore, LocalPackageStore>();
                services.AddSingleton<ScreenEnrollmentService>();

                // Attach ScreenTokenDelegatingHandler so every Screen Manager request automatically carries scr_<id>.<secret>.
                services.AddScreenManagerClient(configureOptions: clientOptions =>
                {
                        clientOptions.BaseAddress = options.ScreenManagerProxyBaseUrl;
                })
                .AddHttpMessageHandler<ScreenTokenDelegatingHandler>();

                // Configure HighscoreServiceClient with Hub primary + local SQLite fallback.
                // Attach ScreenTokenDelegatingHandler so Hub writes carry scr_<id>.<secret>, guarded by HubConnectivityHandler.
                services.AddHighscoreServiceClient(
                        options: new HighscoreServiceClientOptions
                        {
                                PrimaryBaseAddress = new Uri(uriString: options.HighscoreHubProxyBaseUrl),
                                FallbackBaseAddress = new Uri(uriString: options.LocalHighscoreBaseUrl),
                                HubTimeoutSeconds = options.HubTimeoutSeconds
                        },
                        configurePrimaryClient: primaryBuilder =>
                        {
                                primaryBuilder
                                        .AddHttpMessageHandler<ScreenTokenDelegatingHandler>()
                                        .AddHttpMessageHandler<HubConnectivityHandler>();
                        });

                services.AddHostedService<ScreenManagerHostedWorker>();
                return services;
        }
}


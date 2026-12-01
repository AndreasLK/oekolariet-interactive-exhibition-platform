using ContentService.Sdk;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.Queries;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Infrastructure.Assets;
using ScreenManagerService.Infrastructure.BackgroundServices;
using ScreenManagerService.Infrastructure.Forwarding;
using ScreenManagerService.Infrastructure.Persistence;
using ScreenManagerService.Infrastructure.Queries;
using ScreenManagerService.Infrastructure.Repositories;
using ScreenManagerService.Infrastructure.Security;

namespace ScreenManagerService.Infrastructure.DependencyInjection;

/// <summary>
/// Registers <c>ScreenManagerService.Infrastructure</c> persistence, security, forwarding, asset proxy, and worker services.
/// </summary>
/// <remarks>
/// Serves as the infrastructure composition root so the API host only needs a single registration call without
/// referencing concrete EF Core, HTTP, or hashing implementations directly.
/// </remarks>
public static class InfrastructureServiceCollectionExtensions
{
        /// <summary>
        /// Registers SQL Server persistence, repositories, queries, HTTP forwarding, ContentService image proxying,
        /// and optionally <see cref="ScreenHealthMonitorWorker"/>.
        /// </summary>
        /// <remarks>
        /// Non-standard DI registration toggle: Exposes <paramref name="registerHealthMonitorWorker"/> directly on the
        /// infrastructure extension method instead of unconditionally registering <see cref="ScreenHealthMonitorWorker"/>.
        /// <para>
        /// What we gain (Pros): Integration tests and design-time/migration hosts can wire the full persistence and HTTP
        /// stack without launching background SQL polling timers that race with test assertions.
        /// What we lose (Cons): Callers must leave the default <see langword="true"/> enabled in production API hosts
        /// or offline presence detection will not run automatically.
        /// </para>
        /// </remarks>
        /// <param name="services">The service collection to configure.</param>
        /// <param name="configuration">Application configuration providing connection strings and <c>ContentService</c> SDK settings.</param>
        /// <param name="registerHealthMonitorWorker">
        /// <see langword="true"/> to register <see cref="ScreenHealthMonitorWorker"/> as a hosted service;
        /// <see langword="false"/> to omit background polling (typically in tests).
        /// </param>
        /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
        public static IServiceCollection AddScreenManagerInfrastructure(
                this IServiceCollection services,
                IConfiguration configuration,
                bool registerHealthMonitorWorker = true)
        {
                // Configure EF Core SQL Server with transient fault retries; resolve IConfiguration lazily so WebApplicationFactory
                // overrides applied after Program.cs service registration are respected.
                // Note that multi-step manual transactions (such as ScreenCommandRepository.DispatchPendingAsync) must wrap work in Database.CreateExecutionStrategy().
                services.AddDbContext<ScreenManagerDbContext>(optionsAction: (serviceProvider, options) =>
                {
                        IConfiguration resolvedConfiguration = serviceProvider.GetRequiredService<IConfiguration>();
                        string? connectionString = resolvedConfiguration.GetConnectionString(name: PersistenceConstants.CONNECTION_STRING_NAME);
                        options.UseSqlServer(
                                connectionString: connectionString,
                                sqlServerOptionsAction: sql => sql.EnableRetryOnFailure(maxRetryCount: PersistenceConstants.DEFAULT_MAX_RETRY_COUNT));
                });

                // Register dedicated named HttpClients so connection pooling and handler lifetimes are managed by IHttpClientFactory
                // without sharing configuration between screen command forwarding and UI editor webhooks.
                services.AddHttpClient(name: HttpScreenRequestForwarder.HTTP_CLIENT_NAME);
                services.AddHttpClient(name: ScreenStatusNotifier.WEBHOOK_CLIENT_NAME);

                // Stateless services use Singleton lifetime; EF Core-backed repositories/queries and SDK proxies use Scoped lifetime.
                // Named HttpClients from IHttpClientFactory are safe inside both Singleton and Scoped services because
                // CreateClient() borrows pooled handlers without holding onto disposed sockets.
                // Gain: Zero captive-dependency risk across worker scopes and HTTP requests.
                // Loss: HttpScreenRequestForwarder is registered Scoped for symmetry with request handlers even though it holds no per-request state.
                services.AddSingleton<IScreenSecretHasher, ScreenSecretHasher>();
                services.AddScoped<IScreenRepository, ScreenRepository>();
                services.AddScoped<IScreenCommandRepository, ScreenCommandRepository>();
                services.AddScoped<IScreenAllowedAssetRepository, SqlServerScreenAllowedAssetRepository>();
                services.AddScoped<IScreenQueries, ScreenQueries>();
                services.AddScoped<IScreenRequestForwarder, HttpScreenRequestForwarder>();
                services.AddSingleton<IScreenStatusNotifier, ScreenStatusNotifier>();
                services.AddContentServiceSdk(configuration: configuration);
                services.AddScoped<IContentImageProxy, ContentServiceImageProxy>();

                // Allow integration tests to opt out of background polling so Testcontainers assertions remain deterministic.
                if (registerHealthMonitorWorker)
                {
                        services.AddHostedService<ScreenHealthMonitorWorker>();
                }

                return services;
        }
}


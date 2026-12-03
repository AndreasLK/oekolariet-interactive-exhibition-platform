using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScreenManagerService.Application.CommandHandlers;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.QueryHandlers;
using ScreenManagerService.Application.Options;
using ScreenManagerService.Application.QueryHandlers;

namespace ScreenManagerService.Application.DependencyInjection;

/// <summary>
/// Registers <c>ScreenManagerService.Application</c> options and command/query handlers.
/// </summary>
/// <remarks>
/// Non-standard CQRS-style DI registration: Splits operations into <c>CommandHandlers</c> (<c>I*CommandHandler</c>),
/// authorization-heavy <c>QueryHandlers</c> (<see cref="IStreamScreenAssetQueryHandler"/>), and read-only <see cref="Interfaces.Queries.IScreenQueries"/>,
/// registered explicitly with <see cref="TimeProvider.System"/> instead of using MediatR, assembly scanning, or concrete <c>UseCases/*</c> classes (as in <c>ContentService</c>).
/// <para>
/// What we gain (Pros): Fast startup without reflection scanning, AOT-friendly explicit dependency graphs, easy endpoint-level mocking via handler interfaces, and deterministic time injection across all handlers.
/// What we lose (Cons): Each new command or query handler requires adding an interface and an explicit <c>AddScoped</c> registration here.
/// </para>
/// </remarks>
public static class ApplicationServiceCollectionExtensions
{
        /// <summary>
        /// Registers application-layer command/query handlers, <see cref="TimeProvider.System"/>, and binds
        /// <see cref="ScreenManagerOptions"/> from configuration.
        /// </summary>
        /// <param name="services">The target <see cref="IServiceCollection"/>.</param>
        /// <param name="configuration">Application configuration containing the <see cref="ScreenManagerOptions.SECTION_NAME"/> section.</param>
        /// <returns>The same <see cref="IServiceCollection"/> instance for fluent chaining.</returns>
        public static IServiceCollection AddScreenManagerApplication(
                this IServiceCollection services,
                IConfiguration configuration)
        {
                // Bind ScreenManagerOptions so handlers receive live IOptions<ScreenManagerOptions> snapshots.
                services.Configure<ScreenManagerOptions>(
                        config: configuration.GetSection(key: ScreenManagerOptions.SECTION_NAME));

                // Register TimeProvider.System as a singleton; tests can replace it with FakeTimeProvider via DI overrides.
                services.AddSingleton(implementationInstance: TimeProvider.System);

                // Register each command and query handler as Scoped to align with scoped EF Core repositories and DbContext lifetimes.
                services.AddScoped<IEnrollScreenCommandHandler, EnrollScreenCommandHandler>();
                services.AddScoped<IApproveScreenCommandHandler, ApproveScreenCommandHandler>();
                services.AddScoped<IRevokeScreenCommandHandler, RevokeScreenCommandHandler>();
                services.AddScoped<IRotateScreenSecretCommandHandler, RotateScreenSecretCommandHandler>();
                services.AddScoped<IValidateScreenTokenCommandHandler, ValidateScreenTokenCommandHandler>();
                services.AddScoped<IUpdateScreenMetadataCommandHandler, UpdateScreenMetadataCommandHandler>();
                services.AddScoped<IRecordScreenHeartbeatCommandHandler, RecordScreenHeartbeatCommandHandler>();
                services.AddScoped<ScreenCommandEnqueuer>();
                services.AddScoped<ScreenDirectDispatcher>();
                services.AddScoped<IDispatchScreenRequestCommandHandler, DispatchScreenRequestCommandHandler>();
                services.AddScoped<IAcknowledgeScreenCommandHandler, AcknowledgeScreenCommandHandler>();
                services.AddScoped<IStreamScreenAssetQueryHandler, StreamScreenAssetQueryHandler>();

                return services;
        }
}


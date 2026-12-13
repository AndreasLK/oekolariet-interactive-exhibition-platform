namespace ScreenServer.Application.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ScreenServer.Application.CommandHandlers.Kiosk;
using ScreenServer.Application.CommandHandlers.ScreenManager;
using ScreenServer.Application.Common;
using ScreenServer.Application.Interfaces.CommandHandlers.Kiosk;
using ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;
using ScreenServer.Application.Interfaces.Highscore;
using ScreenServer.Application.Interfaces.Services;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;

/// <summary>
/// Registers Screen Server Application layer services, single-command handlers, and validators.
/// </summary>
public static class ApplicationServiceCollectionExtensions
{
        /// <summary>
        /// Adds Screen Server Application services and single-command handlers to the DI container.
        /// </summary>
        /// <param name="services">The target service collection.</param>
        /// <returns>The updated service collection.</returns>
        public static IServiceCollection AddScreenServerApplication(this IServiceCollection services)
        {
                ArgumentNullException.ThrowIfNull(argument: services);

                services.AddSingleton<IValidateOptions<ScreenServerOptions>, ScreenServerOptionsValidator>();
                services.AddSingleton<PackageIntegrityVerifier>();
                services.AddSingleton<PackageDocumentRewriter>();
                services.AddSingleton<DevSeedPackageLoader>();
                services.AddSingleton<IApprovedPlayerNameValidator, ApprovedPlayerNameValidator>();
                services.AddSingleton<PlayerNameSanitizer>();

                services.AddScoped<ILeaderboardQueryService, LeaderboardQueryService>();
                services.AddScoped<IKioskCommandHandler, ValidatePlayerNameCommandHandler>();
                services.AddScoped<IKioskCommandHandler, SubmitScoreCommandHandler>();
                services.AddScoped<IKioskCommandHandler, FetchLeaderboardCommandHandler>();
                services.AddScoped<IKioskCommandHandler, FetchStatsCommandHandler>();
                services.AddScoped<IKioskCommandHandler, SetGuestSessionCommandHandler>();
                services.AddScoped<IKioskCommandRouter, KioskCommandRouter>();

                services.AddSingleton<IScreenCommandHandler, UpdateUiCommandHandler>();
                services.AddSingleton<IScreenCommandHandler, ReloadCommandHandler>();
                services.AddSingleton<IScreenCommandProcessor, ScreenCommandProcessor>();

                return services;
        }
}


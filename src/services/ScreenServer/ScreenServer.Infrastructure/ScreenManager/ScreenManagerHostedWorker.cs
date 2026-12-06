namespace ScreenServer.Infrastructure.ScreenManager;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Exceptions;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Options;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Entities;

/// <summary>
/// Thin background scheduling loop that initializes local packages on startup, sends heartbeats
/// through the Reverse Proxy, and delegates leased commands to <see cref="IScreenCommandProcessor"/>.
/// </summary>
/// <remarks>
/// NON-STANDARD DECISION: Always reports the Screen Server's own enrollment/package state even if
/// <c>ScreenManagerService</c> is unreachable, retrying on <c>HeartbeatIntervalSeconds</c> without crashing the host.
/// WHY: Exhibition kiosks must keep running their cached offline UI package regardless of central server availability.
/// </remarks>
public sealed class ScreenManagerHostedWorker : BackgroundService
{
        private readonly ILocalPackageStore _packageStore;
        private readonly DevSeedPackageLoader _seedLoader;
        private readonly ScreenEnrollmentService _enrollmentService;
        private readonly IScreenManagerClient _screenManagerClient;
        private readonly IScreenCommandProcessor _commandProcessor;
        private readonly IOptions<ScreenServerOptions> _options;
        private readonly ILogger<ScreenManagerHostedWorker> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenManagerHostedWorker"/>.
        /// </summary>
        /// <param name="packageStore">Local atomic package store.</param>
        /// <param name="seedLoader">Sample seed package generator for standalone startup.</param>
        /// <param name="enrollmentService">Screen Manager enrollment coordinator.</param>
        /// <param name="screenManagerClient">Screen Manager SDK client.</param>
        /// <param name="commandProcessor">Command execution and ack processor.</param>
        /// <param name="options">Screen Server configuration options.</param>
        /// <param name="logger">Structured logger.</param>
        public ScreenManagerHostedWorker(
                ILocalPackageStore packageStore,
                DevSeedPackageLoader seedLoader,
                ScreenEnrollmentService enrollmentService,
                IScreenManagerClient screenManagerClient,
                IScreenCommandProcessor commandProcessor,
                IOptions<ScreenServerOptions> options,
                ILogger<ScreenManagerHostedWorker> logger)
        {
                ArgumentNullException.ThrowIfNull(argument: packageStore);
                ArgumentNullException.ThrowIfNull(argument: seedLoader);
                ArgumentNullException.ThrowIfNull(argument: enrollmentService);
                ArgumentNullException.ThrowIfNull(argument: screenManagerClient);
                ArgumentNullException.ThrowIfNull(argument: commandProcessor);
                ArgumentNullException.ThrowIfNull(argument: options);
                ArgumentNullException.ThrowIfNull(argument: logger);

                this._packageStore = packageStore;
                this._seedLoader = seedLoader;
                this._enrollmentService = enrollmentService;
                this._screenManagerClient = screenManagerClient;
                this._commandProcessor = commandProcessor;
                this._options = options;
                this._logger = logger;
        }

        /// <inheritdoc />
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
                // Load persisted offline experience (or seed sample) before any network calls so kiosk boots offline.
                await this.InitializeLocalPackageAsync(cancellationToken: stoppingToken);

                TimeSpan interval = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatIntervalSeconds);
                using PeriodicTimer timer = new(period: interval);

                // Run one cycle immediately so enrollment/heartbeat starts without waiting a full interval.
                await this.RunCycleSafelyAsync(cancellationToken: stoppingToken);

                while (await timer.WaitForNextTickAsync(cancellationToken: stoppingToken))
                {
                        await this.RunCycleSafelyAsync(cancellationToken: stoppingToken);
                }
        }

        /// <summary>
        /// Loads any previously persisted bundle from disk, or seeds the built-in sample package when configured.
        /// </summary>
        /// <param name="cancellationToken">Host shutdown token.</param>
        /// <returns>A task representing startup package initialization.</returns>
        private async Task InitializeLocalPackageAsync(CancellationToken cancellationToken)
        {
                await this._packageStore.InitializeFromDiskAsync(cancellationToken: cancellationToken);

                // Only seed on a clean disk when SeedSamplePackageOnStartup=true so production screens keep their real content.
                if (this._packageStore.CurrentPackage is null && this._options.Value.SeedSamplePackageOnStartup)
                {
                        ScreenBundlePackage sample = this._seedLoader.CreateSamplePackage();
                        await this._packageStore.DeployAsync(package: sample, force: true, cancellationToken: cancellationToken);
                }
        }

        /// <summary>
        /// Runs one enrollment, heartbeat, and pending-command cycle without letting transient network errors crash the worker.
        /// </summary>
        /// <param name="cancellationToken">Host shutdown token.</param>
        /// <returns>A task representing one heartbeat cycle.</returns>
        private async Task RunCycleSafelyAsync(CancellationToken cancellationToken)
        {
                try
                {
                        ScreenManagerIdentity? identity = await this._enrollmentService.EnsureEnrolledAsync(cancellationToken: cancellationToken);

                        if (identity is null || string.IsNullOrWhiteSpace(value: identity.Secret))
                        {
                                return;
                        }

                        // Leave LocalIpAddress null so ScreenManagerService records the actual observed source IP from the HTTP connection.
                        // CanAcceptChanges tells ScreenManager whether an active guest session is currently locking out non-forced UI pushes.
                        RecordScreenHeartbeatRequest heartbeat = new(
                                LocalIpAddress: null,
                                ReachableBaseUrl: this._options.Value.KioskBaseUrl,
                                AppVersion: this._options.Value.AppVersion,
                                Specs: null,
                                AcknowledgedCommandIds: null,
                                CanAcceptChanges: !this._packageStore.IsGuestActive,
                                KioskPort: this._options.Value.KioskPort);

                        ScreenHeartbeatResponse response = await this._screenManagerClient.RecordHeartbeatAsync(
                                screenId: identity.ScreenId,
                                request: heartbeat,
                                cancellationToken: cancellationToken);

                        // MarkApprovedIfNeededAsync is a no-op once the identity is already saved as Approved.
                        await this._enrollmentService.MarkApprovedIfNeededAsync(identity: identity, cancellationToken: cancellationToken);
                        await this._commandProcessor.ProcessPendingBatchAsync(
                                screenId: identity.ScreenId,
                                commands: response.PendingCommands,
                                cancellationToken: cancellationToken);
                }
                catch (ScreenManagerApiException ex)
                {
                        // HTTP 401/403 is expected while waiting for an admin to approve a newly enrolled screen.
                        this._logger.LogDebug(
                                exception: ex,
                                message: "Screen Manager heartbeat skipped ({StatusCode}). Screen may be pending approval.",
                                ex.StatusCode);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                {
                        // Network outages are non-fatal; the Kiosk UI continues serving the cached local package offline.
                        this._logger.LogDebug(
                                exception: ex,
                                message: "Screen Manager unreachable through Reverse Proxy; running autonomously offline.");
                }
        }
}


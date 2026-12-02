using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Application.Options;

namespace ScreenManagerService.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically sweeps SQL Server for screens whose heartbeats have expired and notifies observers of offline transitions.
/// </summary>
/// <remarks>
/// Non-standard presence monitoring: Polls SQL Server on a timer via <see cref="ScreenHealthMonitorWorker"/>
/// instead of using Redis key-expiration TTLs, SignalR/WebSocket connections, or distributed worker leases.
/// <para>
/// What we gain (Pros): Zero extra state-store dependencies (SQL Server is the single source of truth), tolerance for
/// NAT/intermittent kiosk networks via HTTP heartbeats, and atomic SQL <c>UPDATE ... OUTPUT INSERTED</c> transitions
/// so concurrent API replicas never emit duplicate offline notifications for the same timeout event.
/// What we lose (Cons): Offline detection is bounded by <see cref="ScreenManagerOptions.HeartbeatTimeoutSeconds"/> plus
/// <see cref="ScreenManagerOptions.HealthCheckIntervalSeconds"/> rather than instantaneous TCP disconnect detection.
/// </para>
/// Non-standard background worker testability: Exposes <see cref="SweepOnceAsync"/> publicly and resolves scoped EF Core
/// services per tick using <see cref="IServiceScopeFactory"/> and <see cref="TimeProvider"/> instead of keeping all logic
/// private inside <see cref="ExecuteAsync"/>.
/// <para>
/// What we gain (Pros): Prevents captive-dependency leaks from a singleton <see cref="BackgroundService"/> into scoped
/// <c>DbContext</c> instances, and enables deterministic, sleep-free unit and integration tests.
/// What we lose (Cons): Exposes an internal execution step (<see cref="SweepOnceAsync"/>) on the public class surface.
/// </para>
/// </remarks>
public sealed class ScreenHealthMonitorWorker : BackgroundService
{
        /// <summary>Factory used to create a fresh DI scope per sweep so scoped repositories and <c>DbContext</c> are disposed cleanly.</summary>
        private readonly IServiceScopeFactory _scopeFactory;

        /// <summary>Snapshot-agnostic options monitor providing heartbeat timeout and sweep interval thresholds.</summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>Abstracted clock allowing deterministic time advancement in tests.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>Logger for recording sweep failures without crashing the background host.</summary>
        private readonly ILogger<ScreenHealthMonitorWorker> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenHealthMonitorWorker"/>.
        /// </summary>
        /// <param name="scopeFactory">Factory for creating per-sweep <see cref="AsyncServiceScope"/> instances.</param>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> thresholds.</param>
        /// <param name="timeProvider">Clock used for calculating expiration cutoffs and sweep delays.</param>
        /// <param name="logger">Structured logger for background sweep diagnostics.</param>
        public ScreenHealthMonitorWorker(
                IServiceScopeFactory scopeFactory,
                IOptions<ScreenManagerOptions> options,
                TimeProvider timeProvider,
                ILogger<ScreenHealthMonitorWorker> logger)
        {
                this._scopeFactory = scopeFactory;
                this._options = options;
                this._timeProvider = timeProvider;
                this._logger = logger;
        }

        /// <summary>
        /// Executes a single offline presence sweep and notifies observers for screens that newly transitioned offline.
        /// </summary>
        /// <remarks>
        /// Creates a short-lived <see cref="AsyncServiceScope"/> per invocation so the scoped <c>ScreenManagerDbContext</c>
        /// does not accumulate tracked entities or hold stale connections across background ticks.
        /// </remarks>
        /// <param name="cancellationToken">Token used to abort the sweep and any downstream notifications.</param>
        /// <returns>The identifiers of screens atomically flipped from online to offline during this sweep.</returns>
        public async Task<IReadOnlyList<Guid>> SweepOnceAsync(CancellationToken cancellationToken = default)
        {
                // Compute the heartbeat expiration cutoff using TimeProvider so tests can advance virtual time deterministically.
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();
                TimeSpan timeout = TimeSpan.FromSeconds(seconds: this._options.Value.HeartbeatTimeoutSeconds);
                DateTimeOffset cutoffUtc = utcNow.Subtract(value: timeout);

                // Resolve scoped persistence services inside an explicit async scope to avoid captive-dependency issues
                // inside this singleton BackgroundService.
                await using AsyncServiceScope scope = this._scopeFactory.CreateAsyncScope();
                IScreenRepository repository = scope.ServiceProvider.GetRequiredService<IScreenRepository>();
                IScreenStatusNotifier notifier = scope.ServiceProvider.GetRequiredService<IScreenStatusNotifier>();

                // Atomically flip only currently Online screens whose LastHeartbeatUtc precedes cutoffUtc.
                // Because SQL Server returns only the transitioned rows, parallel workers cannot double-notify.
                IReadOnlyList<Guid> newlyOfflineIds = await repository.MarkExpiredScreensOfflineAsync(
                        cutoffUtc: cutoffUtc,
                        utcNow: utcNow,
                        cancellationToken: cancellationToken);

                // Skip notification I/O completely when no screens transitioned offline on this tick.
                if (newlyOfflineIds.Count > 0)
                {
                        await notifier.NotifyScreensOfflineAsync(
                                screenIds: newlyOfflineIds,
                                detectedAtUtc: utcNow,
                                cancellationToken: cancellationToken);
                }

                return newlyOfflineIds;
        }

        /// <summary>
        /// Runs the periodic background sweep loop until the host requests shutdown.
        /// </summary>
        /// <remarks>
        /// Waits before the first sweep to let the host finish startup/migrations, clamps the sweep interval to at least
        /// 1 second to prevent CPU-spinning loops on misconfiguration, and swallows non-cancellation exceptions so transient
        /// SQL errors do not terminate the hosted service.
        /// </remarks>
        /// <param name="stoppingToken">Token signaled by the .NET host when graceful shutdown begins.</param>
        /// <returns>A <see cref="Task"/> representing the lifetime of the background loop.</returns>
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
                // Clamp the interval to at least 1 second so a zero or negative config value cannot trigger a tight spin loop.
                TimeSpan interval = TimeSpan.FromSeconds(seconds: Math.Max(val1: 1, val2: this._options.Value.HealthCheckIntervalSeconds));

                while (!stoppingToken.IsCancellationRequested)
                {
                        try
                        {
                                // Delay first using the injected TimeProvider so host startup stays responsive and tests stay deterministic.
                                await Task.Delay(delay: interval, timeProvider: this._timeProvider, cancellationToken: stoppingToken);
                                await this.SweepOnceAsync(cancellationToken: stoppingToken);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                        {
                                // Normal host shutdown path: exit cleanly without logging an error.
                                break;
                        }
                        catch (Exception ex)
                        {
                                // Log and continue so transient SQL Server or webhook blips do not kill the background monitor.
                                this._logger.LogError(exception: ex, message: "Screen health monitor sweep failed.");
                        }
                }
        }
}


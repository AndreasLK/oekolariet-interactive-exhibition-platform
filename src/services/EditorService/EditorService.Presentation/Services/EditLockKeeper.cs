using EditorService.Sdk.Clients;
using EditorService.Sdk.EditLocks.Responses;
using EditorService.Sdk.Errors;
using Microsoft.JSInterop;

namespace EditorService.Presentation.Services
{
        /// <summary>
        /// Takes the edit lock for one game, keeps it while the employee is active, and gives it back
        /// when she leaves the editor or has not touched anything for 15 minutes. Tells the page if the lock is lost.
        /// </summary>
        public sealed class EditLockKeeper : IAsyncDisposable
        {
                private const string DEVICE_NAME_PREFIX = "Editor (browser)";
                private const string DEVICE_ID_KEY = "editor-device-id";
                private const string INACTIVE_MESSAGE = "Du har ikke rørt noget i 15 minutter, så spillet er låst op for andre.";
                private const int STATUS_CONFLICT = 409;
                private const int STATUS_LOCKED = 423;
                private const int STATUS_NOT_FOUND = 404;
                private const string LOCK_REQUIRED_TITLE = "Du har ikke låsen";

                // How often we check. Every minute, so inactivity is found within a minute.
                private static readonly TimeSpan CHECK_INTERVAL = TimeSpan.FromMinutes(1);

                // The lock lasts 15 minutes in the domain, so renewing every 5 minutes keeps it alive with room to spare.
                private static readonly TimeSpan RENEW_INTERVAL = TimeSpan.FromMinutes(5);

                // No clicks or key presses for this long → the lock is given back.
                private static readonly TimeSpan INACTIVITY_LIMIT = TimeSpan.FromMinutes(15);

                private readonly EditorApiClient _api;
                private readonly TimeProvider _timeProvider;
                private readonly SemaphoreSlim _operationGate = new(initialCount: 1, maxCount: 1);
                private PeriodicTimer? _checkTimer;
                private CancellationTokenSource? _renewCancellation;
                private Guid _gameId;
                private DateTimeOffset _lastActivityAt;
                private DateTimeOffset _lastRenewedAt;
                private bool _isDisposed;
                private readonly IJSRuntime _js;

                /// <summary>
                /// Initializes a new instance of the <see cref="EditLockKeeper"/> class.
                /// </summary>
                /// <param name="api">Calls EditorService.Api.</param>
                /// <param name="timeProvider">Gives the current time. A fake one can be used in tests.</param>
                /// <param name="js">Reads and writes the device ID in local storage.</param>
                public EditLockKeeper(EditorApiClient api, TimeProvider timeProvider, IJSRuntime js)
                {
                        this._api = api;
                        this._timeProvider = timeProvider;
                        this._js = js;
                }

                /// <summary>Gets the lock token, or <see langword="null"/> when no lock is held.</summary>
                public Guid? LockToken { get; private set; }

                /// <summary>
                /// Takes the lock. Throws <see cref="EditorApiException"/> with 423 when someone else holds it,
                /// or 404 when the game does not exist. The page decides what to do then.
                /// </summary>
                /// <param name="gameId">The game to lock.</param>
                /// <param name="cancellationToken">Stops the call if the page is closed.</param>
                public async Task AcquireAsync(Guid gameId, CancellationToken cancellationToken = default)
                {
                        string deviceName = await this.GetDeviceNameAsync(cancellationToken: cancellationToken);
                        EditLockResponse response = await this._api.AcquireLockAsync(gameId: gameId, deviceName: deviceName, cancellationToken: cancellationToken);

                        DateTimeOffset now = this._timeProvider.GetUtcNow();
                        this._gameId = gameId;
                        this.LockToken = response.LockToken;
                        this._lastActivityAt = now;
                        this._lastRenewedAt = now;
                }

                /// <summary>Gets this browser's own device name. Creates and saves an id the first time.</summary>
                private async Task<string> GetDeviceNameAsync(CancellationToken cancellationToken)
                {
                        // 1. Has this browser been here before?
                        string? deviceId = await this._js.InvokeAsync<string?>("localStorage.getItem", cancellationToken, DEVICE_ID_KEY);

                        // 2. No: create a new id and save it in the browser.
                        if (string.IsNullOrWhiteSpace(deviceId))
                        {
                                deviceId = Guid.NewGuid().ToString();
                                await this._js.InvokeVoidAsync("localStorage.setItem", cancellationToken, DEVICE_ID_KEY, deviceId);
                        }

                        return $"{DEVICE_NAME_PREFIX} {deviceId}";
                }

                /// <summary>
                /// Tells the keeper that the employee did something, e.g. clicked or typed.
                /// As long as this happens within 15 minutes, she keeps the lock.
                /// </summary>
                public void MarkActivity()
                {
                        this._lastActivityAt = this._timeProvider.GetUtcNow();
                }

                /// <summary>
                /// Serializes lock-guarded edit operations with background lock renewals so concurrent requests
                /// from the same tab never race on the server's concurrency stamp.
                /// </summary>
                /// <param name="operation">The operation to execute with the active lock token.</param>
                /// <param name="cancellationToken">Stops waiting if the caller cancels.</param>
                /// <returns><see langword="true"/> if the operation ran; <see langword="false"/> if the lock is no longer held.</returns>
                public async Task<bool> RunSerializedAsync(Func<Guid, Task> operation, CancellationToken cancellationToken = default)
                {
                        if (this._isDisposed || this.LockToken is null)
                        {
                                return false;
                        }

                        try
                        {
                                await this._operationGate.WaitAsync(cancellationToken: cancellationToken);
                        }
                        catch (ObjectDisposedException)
                        {
                                return false;
                        }

                        try
                        {
                                if (this._isDisposed || this.LockToken is not Guid lockToken)
                                {
                                        return false;
                                }

                                // Every change counts as activity, also a resize that started on a corner handle.
                                this.MarkActivity();
                                await operation(arg: lockToken);
                                return true;
                        }
                        finally
                        {
                                this.ReleaseGateQuietly();
                        }
                }

                /// <summary>
                /// Starts checking the lock every minute in the background.
                /// </summary>
                /// <param name="onLockLost">Called with a message if the lock is lost, so the page can send the employee away.</param>
                public void StartRenewing(Func<string, Task> onLockLost)
                {
                        this._checkTimer = new PeriodicTimer(period: CHECK_INTERVAL, timeProvider: this._timeProvider);
                        this._renewCancellation = new CancellationTokenSource();

                        // Runs in the background. We do not wait for it, because it runs until the page closes.
                        _ = this.CheckLoopAsync(timer: this._checkTimer, onLockLost: onLockLost, cancellationToken: this._renewCancellation.Token);
                }

                /// <summary>
                /// Checks the lock every minute until the page closes or the lock is lost.
                /// </summary>
                private async Task CheckLoopAsync(PeriodicTimer timer, Func<string, Task> onLockLost, CancellationToken cancellationToken)
                {
                        // WaitForNextTickAsync returns false when the timer is disposed (the page closed), so the loop just ends.
                        while (await timer.WaitForNextTickAsync())
                        {
                                bool lockIsStillHeld = await this.CheckOnceAsync(onLockLost: onLockLost, cancellationToken: cancellationToken);
                                if (!lockIsStillHeld)
                                {
                                        return;
                                }
                        }
                }

                /// <summary>
                /// One check: give the lock back if the employee is inactive, renew it if it is time, otherwise do nothing.
                /// </summary>
                /// <returns><see langword="true"/> if the lock is still held; otherwise <see langword="false"/>.</returns>
                private async Task<bool> CheckOnceAsync(Func<string, Task> onLockLost, CancellationToken cancellationToken)
                {
                        DateTimeOffset now = this._timeProvider.GetUtcNow();

                        // 1. No clicks or key presses for 15 minutes: give the lock back, so others can edit.
                        if (now - this._lastActivityAt >= INACTIVITY_LIMIT)
                        {
                                await this.ReleaseQuietlyAsync();
                                await onLockLost(arg: INACTIVE_MESSAGE);
                                return false;
                        }

                        // 2. Renewed less than 5 minutes ago: nothing to do yet.
                        if (now - this._lastRenewedAt < RENEW_INTERVAL)
                        {
                                return true;
                        }

                        // 3. Time to renew.
                        return await this.TryRenewOnceAsync(onLockLost: onLockLost, cancellationToken: cancellationToken);
                }

                /// <summary>
                /// Renews the lock once while serialized against active editor mutations.
                /// </summary>
                /// <returns><see langword="true"/> if the lock is still held; <see langword="false"/> if it is lost or the page closed.</returns>
                private async Task<bool> TryRenewOnceAsync(Func<string, Task> onLockLost, CancellationToken cancellationToken)
                {
                        if (this._isDisposed)
                        {
                                return false;
                        }

                        try
                        {
                                await this._operationGate.WaitAsync(cancellationToken: cancellationToken);
                        }
                        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
                        {
                                return false;
                        }

                        try
                        {
                                return await this.RenewLockCoreAsync(onLockLost: onLockLost, cancellationToken: cancellationToken);
                        }
                        finally
                        {
                                this.ReleaseGateQuietly();
                        }
                }

                /// <summary>
                /// Executes the lock renewal API call and distinguishes real lock loss from transient or concurrent errors.
                /// </summary>
                private async Task<bool> RenewLockCoreAsync(Func<string, Task> onLockLost, CancellationToken cancellationToken)
                {
                        if (this._isDisposed || this.LockToken is not Guid lockToken)
                        {
                                return false;
                        }

                        try
                        {
                                await this._api.RenewLockAsync(gameId: this._gameId, lockToken: lockToken, cancellationToken: cancellationToken);
                                this._lastRenewedAt = this._timeProvider.GetUtcNow();
                                return true;
                        }
                        catch (EditorApiException exception)
                        {
                                // Only treat explicit lock-loss responses as fatal; transient 401/409 concurrency/5xx should retry next tick.
                                if (!IsLockLostError(exception: exception))
                                {
                                        return true;
                                }

                                this.LockToken = null;
                                await onLockLost(arg: exception.Message);
                                return false;
                        }
                        catch (HttpRequestException)
                        {
                                // A short network problem. Try again at the next check; the lock still has time left.
                                return true;
                        }
                        catch (OperationCanceledException)
                        {
                                // The page closed while the call was running. Stop quietly; DisposeAsync releases the lock.
                                return false;
                        }
                }

                private static bool IsLockLostError(EditorApiException exception)
                {
                        return exception.StatusCode == STATUS_LOCKED
                                || exception.StatusCode == STATUS_NOT_FOUND
                                || (exception.StatusCode == STATUS_CONFLICT
                                        && string.Equals(a: exception.Title, b: LOCK_REQUIRED_TITLE, comparisonType: StringComparison.Ordinal));
                }

                private void ReleaseGateQuietly()
                {
                        try
                        {
                                this._operationGate.Release();
                        }
                        catch (ObjectDisposedException)
                        {
                                // The keeper was disposed while an operation was finishing.
                        }
                }

                /// <summary>
                /// Gives the lock back, if we still hold it. Errors are ignored, because the lock expires by itself after 15 minutes.
                /// </summary>
                private async Task ReleaseQuietlyAsync()
                {
                        if (this.LockToken is not Guid lockToken)
                        {
                                return;
                        }

                        this.LockToken = null;

                        try
                        {
                                await this._api.ReleaseLockAsync(gameId: this._gameId, lockToken: lockToken);
                        }
                        catch (EditorApiException)
                        {
                                // Already released or expired. Nothing to do.
                        }
                        catch (HttpRequestException)
                        {
                                // The API cannot be reached. The lock expires by itself after 15 minutes.
                        }
                }

                /// <summary>
                /// Stops checking and gives the lock back, so others can edit the game right away.
                /// Called automatically when the page closes.
                /// </summary>
                public async ValueTask DisposeAsync()
                {
                        // 1. Stop the loop: disposing the timer ends it, and cancelling stops a call that is running.
                        this._isDisposed = true;
                        this._checkTimer?.Dispose();
                        this._renewCancellation?.Cancel();
                        this._renewCancellation?.Dispose();

                        // 2. Give the lock back.
                        await this.ReleaseQuietlyAsync();
                        this._operationGate.Dispose();
                }
        }
}

using EditorService.Sdk.Clients;
using EditorService.Sdk.EditLocks.Responses;
using EditorService.Sdk.Errors;

namespace EditorService.Presentation.Services
{
        /// <summary>
        /// Takes the edit lock for one game, renews it every 5 minutes while the editor is open,
        /// and gives it back when the editor closes. Tells the page if the lock is lost.
        /// </summary>
        public sealed class EditLockKeeper : IAsyncDisposable
        {
                private const string DEVICE_NAME = "Editor (browser)";

                // The lock lasts 15 minutes in the domain, so renewing every 5 minutes keeps it alive with room to spare.
                private static readonly TimeSpan RENEW_INTERVAL = TimeSpan.FromMinutes(5);

                private readonly EditorApiClient _api;
                private PeriodicTimer? _renewTimer;
                private CancellationTokenSource? _renewCancellation;
                private Guid _gameId;

                /// <summary>
                /// Initializes a new instance of the <see cref="EditLockKeeper"/> class.
                /// </summary>
                /// <param name="api">Calls EditorService.Api.</param>
                public EditLockKeeper(EditorApiClient api)
                {
                        this._api = api;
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
                        EditLockResponse response = await this._api.AcquireLockAsync(gameId: gameId, deviceName: DEVICE_NAME, cancellationToken: cancellationToken);

                        this._gameId = gameId;
                        this.LockToken = response.LockToken;
                }

                /// <summary>
                /// Starts renewing the lock every 5 minutes in the background.
                /// </summary>
                /// <param name="onLockLost">Called with a message if the lock cannot be renewed, so the page can send the employee away.</param>
                public void StartRenewing(Func<string, Task> onLockLost)
                {
                        this._renewTimer = new PeriodicTimer(period: RENEW_INTERVAL);
                        this._renewCancellation = new CancellationTokenSource();

                        // Runs in the background. We do not wait for it, because it runs until the page closes.
                        _ = this.RenewLoopAsync(timer: this._renewTimer, onLockLost: onLockLost, cancellationToken: this._renewCancellation.Token);
                }

                /// <summary>
                /// Waits 5 minutes, renews the lock, and repeats until the page closes or the lock is lost.
                /// </summary>
                /// <param name="timer">Ticks every 5 minutes. Disposing it ends the loop.</param>
                /// <param name="onLockLost">Called with a message if the lock cannot be renewed.</param>
                /// <param name="cancellationToken">Stops a renew call that is running when the page closes.</param>
                private async Task RenewLoopAsync(PeriodicTimer timer, Func<string, Task> onLockLost, CancellationToken cancellationToken)
                {
                        // WaitForNextTickAsync returns false when the timer is disposed (the page closed), so the loop just ends.
                        while (await timer.WaitForNextTickAsync())
                        {
                                bool lockIsStillHeld = await this.TryRenewOnceAsync(onLockLost: onLockLost, cancellationToken: cancellationToken);
                                if (!lockIsStillHeld)
                                {
                                        return;
                                }
                        }
                }

                /// <summary>
                /// Renews the lock once.
                /// </summary>
                /// <param name="onLockLost">Called with a message if the API says the lock is gone.</param>
                /// <param name="cancellationToken">Stops the call if the page closes.</param>
                /// <returns><see langword="true"/> if the lock is still held; <see langword="false"/> if it is lost or the page closed.</returns>
                private async Task<bool> TryRenewOnceAsync(Func<string, Task> onLockLost, CancellationToken cancellationToken)
                {
                        try
                        {
                                await this._api.RenewLockAsync(gameId: this._gameId, lockToken: this.LockToken!.Value, cancellationToken: cancellationToken);
                                return true;
                        }
                        catch (EditorApiException exception)
                        {
                                // The API says no, e.g. 409 because the lock expired or someone else took it. The lock is gone.
                                this.LockToken = null;
                                await onLockLost(arg: exception.Message);
                                return false;
                        }
                        catch (HttpRequestException)
                        {
                                // A short network problem. Try again at the next tick; the lock still has up to 10 minutes left.
                                return true;
                        }
                        catch (OperationCanceledException)
                        {
                                // The page closed while the call was running. Stop quietly; DisposeAsync releases the lock.
                                return false;
                        }
                }

                /// <summary>
                /// Stops renewing and gives the lock back, so others can edit the game right away.
                /// Called automatically when the page closes.
                /// </summary>
                public async ValueTask DisposeAsync()
                {
                        // 1. Stop the renew loop: disposing the timer ends the loop, and cancelling stops a call that is running.
                        this._renewTimer?.Dispose();
                        this._renewCancellation?.Cancel();
                        this._renewCancellation?.Dispose();

                        // 2. Give the lock back, if we still hold it.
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
        }
}

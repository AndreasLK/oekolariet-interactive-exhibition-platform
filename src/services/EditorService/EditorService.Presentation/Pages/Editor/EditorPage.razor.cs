using ALKsPersonalUI.Overlays;
using EditorService.Presentation.Services;
using EditorService.Sdk.Clients;
using EditorService.Sdk.Errors;
using EditorService.Sdk.SortingGames.Responses;
using Microsoft.AspNetCore.Components;
using EditorService.Sdk.SortingGames.Requests;

namespace EditorService.Presentation.Pages.Editor
{
        /// <summary>
        /// The editor for one sorting game. Takes the lock first; if someone else has it,
        /// the employee is sent back to the list. Owns the game and the lock.
        /// </summary>
        public sealed partial class EditorPage : ComponentBase, IAsyncDisposable
        {
                private const int STATUS_LOCKED = 423;
                private const int STATUS_NOT_FOUND = 404;
                private const string GAMES_URL = "/games";
                private const int STATUS_CONFLICT = 409;
                private const string LOCK_REQUIRED_TITLE = "Du har ikke låsen";
                private const string CONCURRENCY_RELOADED_MESSAGE = "Spillet blev opdateret imens. Den nyeste version er indlæst – prøv igen.";

                private SortingGameDetailsResponse? _game;
                private bool _isLoading = true;

                // The receiver or item the employee clicked last, on the stage or in the side panel.
                private Guid? _selectedId;

                /// <summary>The game to edit, from the URL.</summary>
                [Parameter]
                public Guid GameId { get; set; }

                /// <summary>Calls EditorService.Api.</summary>
                [Inject]
                private EditorApiClient Api { get; set; } = default!;

                /// <summary>Takes, renews and releases the lock for this page.</summary>
                [Inject]
                private EditLockKeeper LockKeeper { get; set; } = default!;

                /// <summary>Shows short messages in the corner.</summary>
                [Inject]
                private ToastService Toasts { get; set; } = default!;

                /// <summary>Changes the page.</summary>
                [Inject]
                private NavigationManager Navigation { get; set; } = default!;

                /// <summary>A short line under the title, e.g. "2 kategorier · 5 stykker affald · spilletid 60 sek."</summary>
                private string Summary
                {
                        get
                        {
                                // 1. The game is not loaded yet, so there is nothing to show.
                                if (this._game is null)
                                {
                                        return string.Empty;
                                }

                                // 2. Count what the game contains.
                                int categoryCount = this._game.CategoryReceivers.Count;
                                int itemCount = this._game.CategoryItems.Count;
                                int durationSeconds = this._game.DurationSeconds;

                                // 3. Put it together into one line.
                                return $"{categoryCount} kategorier · {itemCount} stykker affald · spilletid {durationSeconds} sek.";
                        }
                }

                /// <summary>
                /// Runs once when the page opens: take the lock first, then load the game, then keep the lock alive.
                /// </summary>
                protected override async Task OnInitializedAsync()
                {
                        try
                        {
                                // 1. Take the lock. If someone else has it, this throws 423 and we never load the game.
                                await this.LockKeeper.AcquireAsync(gameId: this.GameId);

                                // 2. Load the game with its categories, items and layout.
                                this._game = await this.Api.GetSortingGameAsync(gameId: this.GameId);

                                // 3. Keep the lock alive. If it is lost, send the employee away.
                                this.LockKeeper.StartRenewing(onLockLost: this.HandleLockLostAsync);
                        }
                        catch (EditorApiException exception) when (exception.StatusCode == STATUS_LOCKED)
                        {
                                // Someone else is editing. The message from the domain says who.
                                this.SendAway(message: "Spillet er åbent på en anden computer. Prøv igen senere.");
                        }
                        catch (EditorApiException exception) when (exception.StatusCode == STATUS_NOT_FOUND)
                        {
                                this.SendAway(message: "Spillet findes ikke.");
                        }
                        catch (EditorApiException exception)
                        {
                                this.SendAway(message: exception.Message);
                        }
                        catch (HttpRequestException)
                        {
                                this.SendAway(message: "Kan ikke få forbindelse til Editor API'et. Kører det?");
                        }
                        finally
                        {
                                this._isLoading = false;
                        }
                }

                /// <summary>
                /// Runs one change with the lock token, then loads the game again, so the page always shows what is saved.
                /// Lock-loss conflicts send the employee away; concurrency conflicts reload the game and stay in the editor.
                /// </summary>
                /// <param name="change">The change to make. Gets the lock token.</param>
                private async Task RunChangeAsync(Func<Guid, Task> change)
                {
                        try
                        {
                                // Serialize changes and reloads with background lock renewals so requests never race on ConcurrencyStamp.
                                bool ran = await this.LockKeeper.RunSerializedAsync(operation: async lockToken =>
                                {
                                        await change(arg: lockToken);
                                        this._game = await this.Api.GetSortingGameAsync(gameId: this.GameId);
                                });

                                if (!ran)
                                {
                                        this.SendAway(message: "Du har ikke længere låsen.");
                                }
                        }
                        catch (EditorApiException exception) when (IsLockLostConflict(exception: exception))
                        {
                                // The lock expired or belongs to another editor session.
                                this.SendAway(message: exception.Message);
                        }
                        catch (EditorApiException exception) when (exception.StatusCode == STATUS_CONFLICT)
                        {
                                // Optimistic concurrency conflict while still holding the lock: refresh state instead of kicking out.
                                await this.ReloadGameAfterConflictAsync();
                                this.Toasts.ShowDanger(messageText: CONCURRENCY_RELOADED_MESSAGE);
                        }
                        catch (EditorApiException exception)
                        {
                                // E.g. 400 because the name is empty. Stay in the editor.
                                this.Toasts.ShowDanger(messageText: exception.Message);
                        }
                        catch (HttpRequestException)
                        {
                                this.Toasts.ShowDanger(messageText: "Kan ikke få forbindelse til Editor API'et. Kører det?");
                        }
                }

                private static bool IsLockLostConflict(EditorApiException exception)
                {
                        return exception.StatusCode == STATUS_LOCKED
                                || (exception.StatusCode == STATUS_CONFLICT
                                        && string.Equals(a: exception.Title, b: LOCK_REQUIRED_TITLE, comparisonType: StringComparison.Ordinal));
                }

                private async Task ReloadGameAfterConflictAsync()
                {
                        try
                        {
                                this._game = await this.Api.GetSortingGameAsync(gameId: this.GameId);
                        }
                        catch (EditorApiException)
                        {
                                // Keep existing view state if reload fails; user already sees the conflict toast.
                        }
                        catch (HttpRequestException)
                        {
                                // Network glitch during reload; user already sees the conflict toast.
                        }
                }

                /// <summary>
                /// Called by EditLockKeeper when the lock could not be renewed. Sends the employee back to the list.
                /// </summary>
                private async Task HandleLockLostAsync(string message)
                {
                        // The renew loop runs in the background, so we switch back to the page before changing it.
                        await this.InvokeAsync(workItem: () => this.SendAway(message: $"Du har mistet låsen: {message}"));
                }

                /// <summary>
                /// Shows why, and goes back to the list. The lock is released when the page closes (DisposeAsync).
                /// </summary>
                private void SendAway(string message)
                {
                        this.Toasts.ShowDanger(messageText: message);
                        this.Navigation.NavigateTo(uri: GAMES_URL);
                }

                /// <summary>Goes back to the game's statistics page. The lock is released when the page closes.</summary>
                private void GoBack()
                {
                        this.Navigation.NavigateTo(uri: $"/games/{this.GameId}");
                }

                /// <summary>Raised by EditorStage when a receiver or an item is clicked.</summary>
                private void HandleSelect(Guid id)
                {
                        this._selectedId = id;
                }

                /// <summary>Called on every click, tap or key press in the editor. Keeps the lock while the employee works.</summary>
                private void HandleActivity()
                {
                        this.LockKeeper.MarkActivity();
                }

                /// <summary>
                /// Called by Blazor when the employee leaves the page. Stops renewing and gives the lock back.
                /// </summary>
                public async ValueTask DisposeAsync()
                {
                        await this.LockKeeper.DisposeAsync();
                }

                /// <summary>Changes the game duration.</summary>
                private async Task HandleDurationChangedAsync(int durationSeconds)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.ChangeDurationAsync(gameId: this.GameId, lockToken: lockToken, request: new ChangeDurationRequest(DurationSeconds: durationSeconds)));
                }

                /// <summary>A new screen format was chosen in the side panel: save it, then the stage changes shape.</summary>
                private async Task HandleScreenFormatChangedAsync(string screenFormat)
                {
                        await this.RunChangeAsync(change: lockToken => this.Api.ChangeScreenFormatAsync(
                                gameId: this.GameId, lockToken: lockToken, screenFormat: screenFormat));
                }
        }
}

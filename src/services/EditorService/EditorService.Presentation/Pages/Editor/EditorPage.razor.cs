using ALKsPersonalUI.Overlays;
using EditorService.Presentation.Services;
using EditorService.Sdk.Clients;
using EditorService.Sdk.Errors;
using EditorService.Sdk.SortingGames.Responses;
using Microsoft.AspNetCore.Components;
using EditorService.Sdk.SortingGames.Requests.CategoryItems;
using EditorService.Sdk.SortingGames.Requests.CategoryRecievers;
using EditorService.Sdk.SortingGames.Responses.CategoryItems;
using EditorService.Sdk.SortingGames.Responses.CategoryRecievers;
using EditorService.Sdk.SortingGames.Requests;
using EditorService.Sdk.SortingGames.Responses.Layout;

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
                private const string NEW_CATEGORY_NAME = "Ny kategori";
                private const string NEW_ITEM_NAME = "Nyt affald";

                private SortingGameDetailsResponse? _game;
                private bool _isLoading = true;

                // The receiver or item the employee clicked last. The side panel will use it in the next step.
                private Guid? _selectedId;

                // What the employee is about to delete. Null when the confirm box is closed.
                private PendingDelete? _pendingDelete;

                /// <summary>A delete waiting for "Slet" in the confirm box.</summary>
                /// <param name="Title">The question, e.g. "Slet affaldet "banan"?".</param>
                /// <param name="Message">The text under the question.</param>
                /// <param name="DeleteAsync">The delete to run when the employee confirms.</param>
                private sealed record PendingDelete(string Title, string Message, Func<Task> DeleteAsync);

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
                                this.SendAway(message: exception.Message);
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
                /// 409 sends the employee away; other errors are shown as a toast.
                /// </summary>
                /// <param name="change">The change to make. Gets the lock token.</param>
                private async Task RunChangeAsync(Func<Guid, Task> change)
                {
                        // 1. Without the lock, no changes are allowed.
                        if (this.LockKeeper.LockToken is not Guid lockToken)
                        {
                                this.SendAway(message: "Du har ikke længere låsen.");
                                return;
                        }
                        // Every change counts as activity, also a resize that started on a corner handle.
                        this.LockKeeper.MarkActivity();
                        try
                        {
                                // 2. Make the change, then load the game again (the server is the truth).
                                await change(arg: lockToken);
                                this._game = await this.Api.GetSortingGameAsync(gameId: this.GameId);
                        }
                        catch (EditorApiException exception) when (exception.StatusCode == STATUS_CONFLICT)
                        {
                                // The lock is gone or someone else saved in between.
                                this.SendAway(message: exception.Message);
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

                /// <summary>Goes back to the list. The lock is released when the page closes.</summary>
                private void GoBack()
                {
                        this.Navigation.NavigateTo(uri: GAMES_URL);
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

                /// <summary>Adds "Ny kategori" and selects it, so the employee can rename it right away.</summary>
                private async Task HandleAddCategoryAsync()
                {
                        await this.RunChangeAsync(change: async lockToken =>
                        {
                                AddCategoryReceiverRequest request = new(Name: NEW_CATEGORY_NAME, Color: null, ImageId: null);
                                CategoryReceiverResponse receiver = await this.Api.AddCategoryReceiverAsync(gameId: this.GameId, lockToken: lockToken, request: request);
                                this._selectedId = receiver.Id;
                        });
                }

                /// <summary>Adds "Nyt affald" to a category and selects it.</summary>
                private async Task HandleAddItemAsync(Guid receiverId)
                {
                        await this.RunChangeAsync(change: async lockToken =>
                        {
                                AddCategoryItemRequest request = new(CategoryReceiverId: receiverId, Name: NEW_ITEM_NAME, Explanation: null, ImageId: null);
                                CategoryItemResponse item = await this.Api.AddCategoryItemAsync(gameId: this.GameId, lockToken: lockToken, request: request);
                                this._selectedId = item.Id;
                        });
                }

                /// <summary>Gives a category a new name. Its color and image are sent unchanged.</summary>
                private async Task HandleRenameCategoryAsync((Guid Id, string Name) rename)
                {
                        CategoryReceiverResponse receiver = this._game!.CategoryReceivers.First(predicate: r => r.Id == rename.Id);

                        await this.RunChangeAsync(change: lockToken =>
                        {
                                UpdateCategoryReceiverRequest request = new(Name: rename.Name, Color: receiver.Color, ImageId: receiver.ImageId);
                                return this.Api.UpdateCategoryReceiverAsync(gameId: this.GameId, receiverId: rename.Id, lockToken: lockToken, request: request);
                        });
                }

                /// <summary>Asks before deleting a category, because its items are deleted too.</summary>
                private void AskDeleteCategory(Guid receiverId)
                {
                        CategoryReceiverResponse receiver = this._game!.CategoryReceivers.First(predicate: r => r.Id == receiverId);
                        int itemCount = this._game.CategoryItems.Count(predicate: i => i.CategoryReceiverId == receiverId);

                        string message = "Det kan ikke fortrydes.";
                        if (itemCount > 0)
                        {
                                message = $"Kategorien og dens {itemCount} stk. affald bliver slettet. Det kan ikke fortrydes.";
                        }

                        this._pendingDelete = new PendingDelete(
                                Title: $"Slet kategorien \"{receiver.Name}\"?",
                                Message: message,
                                DeleteAsync: () => this.DeleteCategoryAsync(receiverId: receiverId));
                }

                /// <summary>Deletes a category and its items. Only called after the employee confirmed.</summary>
                private async Task DeleteCategoryAsync(Guid receiverId)
                {
                        await this.RunChangeAsync(change: lockToken => this.Api.RemoveCategoryReceiverAsync(gameId: this.GameId, receiverId: receiverId, lockToken: lockToken));
                        this._selectedId = null;
                }

                /// <summary>Gives an item a new name. Its explanation and image are sent unchanged.</summary>
                private async Task HandleRenameItemAsync((Guid Id, string Name) rename)
                {
                        CategoryItemResponse item = this._game!.CategoryItems.First(predicate: i => i.Id == rename.Id);

                        await this.RunChangeAsync(change: lockToken =>
                        {
                                UpdateCategoryItemRequest request = new(Name: rename.Name, Explanation: item.Explanation, ImageId: item.ImageId);
                                return this.Api.UpdateCategoryItemAsync(gameId: this.GameId, itemId: rename.Id, lockToken: lockToken, request: request);
                        });
                }

                /// <summary>Asks before deleting an item.</summary>
                private void AskDeleteItem(Guid itemId)
                {
                        CategoryItemResponse item = this._game!.CategoryItems.First(predicate: i => i.Id == itemId);

                        this._pendingDelete = new PendingDelete(
                                Title: $"Slet affaldet \"{item.Name}\"?",
                                Message: "Det kan ikke fortrydes.",
                                DeleteAsync: () => this.DeleteItemAsync(itemId: itemId));
                }

                /// <summary>Deletes an item. Only called after the employee confirmed.</summary>
                private async Task DeleteItemAsync(Guid itemId)
                {
                        await this.RunChangeAsync(change: lockToken => this.Api.RemoveCategoryItemAsync(gameId: this.GameId, itemId: itemId, lockToken: lockToken));
                        this._selectedId = null;
                }

                /// <summary>"Slet" in the confirm box: closes the box, then runs the delete it was holding.</summary>
                private async Task ConfirmDeleteAsync()
                {
                        if (this._pendingDelete is not PendingDelete pending)
                        {
                                return;
                        }

                        // Close the box first, so it is gone while the delete runs.
                        this._pendingDelete = null;
                        await pending.DeleteAsync();
                }

                /// <summary>"Annuller", Escape or the backdrop: forget the delete and close the box.</summary>
                private void CancelDelete()
                {
                        this._pendingDelete = null;
                }

                /// <summary>Changes the game duration.</summary>
                private async Task HandleDurationChangedAsync(int durationSeconds)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.ChangeDurationAsync(gameId: this.GameId, lockToken: lockToken, request: new ChangeDurationRequest(DurationSeconds: durationSeconds)));
                }

                /// <summary>Gives a category a new color. Its name and image are sent unchanged.</summary>
                private async Task HandleReceiverColorChangedAsync((Guid Id, string Color) change)
                {
                        CategoryReceiverResponse receiver = this._game!.CategoryReceivers.First(predicate: r => r.Id == change.Id);

                        await this.RunChangeAsync(change: lockToken =>
                        {
                                UpdateCategoryReceiverRequest request = new(Name: receiver.Name, Color: change.Color, ImageId: receiver.ImageId);
                                return this.Api.UpdateCategoryReceiverAsync(gameId: this.GameId, receiverId: change.Id, lockToken: lockToken, request: request);
                        });
                }

                /// <summary>Makes a category larger or smaller.</summary>
                private async Task HandleReceiverScaleChangedAsync((Guid Id, int ScalePercent) change)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.ResizeCategoryReceiverAsync(gameId: this.GameId, receiverId: change.Id, lockToken: lockToken, request: new ResizeCategoryReceiverRequest(ScalePercent: change.ScalePercent)));
                }

                /// <summary>Makes an item larger or smaller.</summary>
                private async Task HandleItemScaleChangedAsync((Guid Id, int ScalePercent) change)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.ResizeCategoryItemAsync(gameId: this.GameId, itemId: change.Id, lockToken: lockToken, request: new ResizeCategoryItemRequest(ScalePercent: change.ScalePercent)));
                }

                /// <summary>Changes how often an item appears.</summary>
                private async Task HandleItemSpawnRateChangedAsync((Guid Id, int Count, int IntervalSeconds) change)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.ChangeSpawnRateAsync(gameId: this.GameId, itemId: change.Id, lockToken: lockToken, request: new ChangeSpawnRateRequest(Count: change.Count, IntervalSeconds: change.IntervalSeconds)));
                }

                /// <summary>A category was dragged to a new place on the stage.</summary>
                private async Task HandleReceiverMovedAsync((Guid Id, double X, double Y) move)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.MoveCategoryReceiverAsync(gameId: this.GameId, receiverId: move.Id, lockToken: lockToken, request: new MoveCategoryReceiverRequest(X: move.X, Y: move.Y)));
                }

                /// <summary>An item's area was moved or resized on the stage.</summary>
                private async Task HandleAreaChangedAsync((Guid Id, AreaResponse Area) change)
                {
                        await this.RunChangeAsync(change: lockToken =>
                        {
                                ChangeSpawnAreaRequest request = new(X: change.Area.X, Y: change.Area.Y, Width: change.Area.Width, Height: change.Area.Height);
                                return this.Api.ChangeSpawnAreaAsync(gameId: this.GameId, itemId: change.Id, lockToken: lockToken, request: request);
                        });
                }
        }
}

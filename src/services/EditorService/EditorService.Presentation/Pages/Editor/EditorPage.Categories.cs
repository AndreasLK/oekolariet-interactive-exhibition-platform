using EditorService.Sdk.SortingGames.Requests.CategoryRecievers;
using EditorService.Sdk.SortingGames.Responses.CategoryRecievers;

namespace EditorService.Presentation.Pages.Editor
{
        /// <summary>
        /// The editor page: everything that changes a category (add, rename, color, size, move, delete).
        /// </summary>
        public sealed partial class EditorPage
        {
                private const string NEW_CATEGORY_NAME = "Ny kategori";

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

                /// <summary>A category was dragged to a new place on the stage.</summary>
                private async Task HandleReceiverMovedAsync((Guid Id, double X, double Y) move)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.MoveCategoryReceiverAsync(gameId: this.GameId, receiverId: move.Id, lockToken: lockToken, request: new MoveCategoryReceiverRequest(X: move.X, Y: move.Y)));
                }
        }
}

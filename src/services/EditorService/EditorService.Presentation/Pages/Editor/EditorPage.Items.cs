using EditorService.Sdk.SortingGames.Requests.CategoryItems;
using EditorService.Sdk.SortingGames.Responses.CategoryItems;
using EditorService.Sdk.SortingGames.Responses.Layout;

namespace EditorService.Presentation.Pages.Editor
{
        /// <summary>
        /// The editor page: everything that changes an item (add, rename, size, spawn rate, area, delete).
        /// </summary>
        public sealed partial class EditorPage
        {
                private const string NEW_ITEM_NAME = "Nyt affald";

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

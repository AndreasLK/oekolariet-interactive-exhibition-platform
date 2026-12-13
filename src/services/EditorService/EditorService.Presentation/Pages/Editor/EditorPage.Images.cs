using ContentService.Sdk.Models;
using EditorService.Sdk.SortingGames.Requests.CategoryItems;
using EditorService.Sdk.SortingGames.Requests.CategoryRecievers;
using EditorService.Sdk.SortingGames.Responses.CategoryItems;
using EditorService.Sdk.SortingGames.Responses.CategoryRecievers;

namespace EditorService.Presentation.Pages.Editor
{
        /// <summary>
        /// The editor page: images on categories and items. The images live in ContentService;
        /// the editor only saves the image's id.
        /// </summary>
        public sealed partial class EditorPage
        {
                // The category or item that gets the image from the gallery or the upload box. Null when neither is open.
                private Guid? _imageTargetId;

                // True when the open gallery or upload modal should assign the chosen image as the game's background image.
                private bool _isBackgroundImageTarget;

                // Is ContentService's gallery open?
                private bool _isGalleryOpen;

                // Is ContentService's upload box open?
                private bool _isUploadOpen;

                // Bumped after an upload completes so the inline image quick-picker reloads its thumbnails.
                private int _imageSuggestionsVersion;

                /// <summary>A quick choice was clicked in the settings: save it right away.</summary>
                private async Task HandleImageChosenAsync((Guid TargetId, Guid ImageId) choice)
                {
                        await this.SetImageAsync(targetId: choice.TargetId, imageId: choice.ImageId);
                }

                /// <summary>"Fjern billede": the category goes back to the drawn bin, the item back to its name.</summary>
                private async Task HandleImageRemovedAsync(Guid targetId)
                {
                        await this.SetImageAsync(targetId: targetId, imageId: null);
                }

                /// <summary>"Flere billeder…": remember who gets the image, then open the gallery.</summary>
                private void OpenGallery(Guid targetId)
                {
                        this._isBackgroundImageTarget = false;
                        this._imageTargetId = targetId;
                        this._isGalleryOpen = true;
                }

                /// <summary>"Fra din computer…": remember who gets the image, then open the upload box.</summary>
                private void OpenUpload(Guid targetId)
                {
                        this._isBackgroundImageTarget = false;
                        this._imageTargetId = targetId;
                        this._isUploadOpen = true;
                }

                /// <summary>A quick choice was clicked for the game's background image: save it right away.</summary>
                private async Task HandleBackgroundImageChosenAsync(Guid imageId)
                {
                        await this.SetBackgroundImageAsync(imageId: imageId);
                }

                /// <summary>"Fjern billede" on the background image: clears the game's background image.</summary>
                private async Task HandleBackgroundImageRemovedAsync()
                {
                        await this.SetBackgroundImageAsync(imageId: null);
                }

                /// <summary>Opens the ContentService gallery targeting the game's background image.</summary>
                private void OpenBackgroundGallery()
                {
                        this._imageTargetId = null;
                        this._isBackgroundImageTarget = true;
                        this._isGalleryOpen = true;
                }

                /// <summary>Opens the ContentService upload modal targeting the game's background image.</summary>
                private void OpenBackgroundUpload()
                {
                        this._imageTargetId = null;
                        this._isBackgroundImageTarget = true;
                        this._isUploadOpen = true;
                }

                /// <summary>The gallery opened or closed itself, e.g. on Escape.</summary>
                private void HandleGalleryOpenChanged(bool isOpen)
                {
                        this._isGalleryOpen = isOpen;
                }

                /// <summary>The upload box opened or closed itself, e.g. on Escape.</summary>
                private void HandleUploadOpenChanged(bool isOpen)
                {
                        this._isUploadOpen = isOpen;
                }

                /// <summary>An image was chosen in the gallery.</summary>
                private async Task HandleGalleryImageSelectedAsync(ContentImageResponse image)
                {
                        this._isGalleryOpen = false;
                        await this.SaveImageOnTargetAsync(imageId: image.Id);
                }

                /// <summary>Images were uploaded from the employee's computer and saved in ContentService.</summary>
                private async Task HandleUploadCompletedAsync(IReadOnlyList<ContentImageResponse> uploaded)
                {
                        this._isUploadOpen = false;

                        if (uploaded.Count == 0)
                        {
                                return;
                        }

                        // Bump version so the side panel's inline quick-picker reloads the newly uploaded images.
                        this._imageSuggestionsVersion++;

                        // Several files can be uploaded at once; the first one is used.
                        await this.SaveImageOnTargetAsync(imageId: uploaded[0].Id);
                }

                /// <summary>Saves the image on the category, item, or game background that was remembered when the box was opened.</summary>
                private async Task SaveImageOnTargetAsync(Guid imageId)
                {
                        if (this._isBackgroundImageTarget)
                        {
                                this._isBackgroundImageTarget = false;
                                await this.SetBackgroundImageAsync(imageId: imageId);
                                return;
                        }

                        if (this._imageTargetId is not Guid targetId)
                        {
                                return;
                        }

                        this._imageTargetId = null;
                        await this.SetImageAsync(targetId: targetId, imageId: imageId);
                }

                /// <summary>Saves or clears the game's background image through the Editor API.</summary>
                private async Task SetBackgroundImageAsync(Guid? imageId)
                {
                        await this.RunChangeAsync(change: lockToken =>
                                this.Api.ChangeBackgroundImageAsync(gameId: this.GameId, lockToken: lockToken, backgroundImageId: imageId));
                }

                /// <summary>Finds out if the id is a category or an item, and saves the image on it.</summary>
                private async Task SetImageAsync(Guid targetId, Guid? imageId)
                {
                        CategoryReceiverResponse? receiver = this._game!.CategoryReceivers.FirstOrDefault(predicate: r => r.Id == targetId);
                        if (receiver is not null)
                        {
                                await this.SetReceiverImageAsync(receiver: receiver, imageId: imageId);
                                return;
                        }

                        CategoryItemResponse? item = this._game.CategoryItems.FirstOrDefault(predicate: i => i.Id == targetId);
                        if (item is not null)
                        {
                                await this.SetItemImageAsync(item: item, imageId: imageId);
                        }
                }

                /// <summary>Gives a category a new image, or none. Its name and color are sent unchanged.</summary>
                private async Task SetReceiverImageAsync(CategoryReceiverResponse receiver, Guid? imageId)
                {
                        await this.RunChangeAsync(change: lockToken =>
                        {
                                UpdateCategoryReceiverRequest request = new(Name: receiver.Name, Color: receiver.Color, ImageId: imageId);
                                return this.Api.UpdateCategoryReceiverAsync(gameId: this.GameId, receiverId: receiver.Id, lockToken: lockToken, request: request);
                        });
                }

                /// <summary>Gives an item a new image, or none. Its name and explanation are sent unchanged.</summary>
                private async Task SetItemImageAsync(CategoryItemResponse item, Guid? imageId)
                {
                        await this.RunChangeAsync(change: lockToken =>
                        {
                                UpdateCategoryItemRequest request = new(Name: item.Name, Explanation: item.Explanation, ImageId: imageId);
                                return this.Api.UpdateCategoryItemAsync(gameId: this.GameId, itemId: item.Id, lockToken: lockToken, request: request);
                        });
                }
        }
}

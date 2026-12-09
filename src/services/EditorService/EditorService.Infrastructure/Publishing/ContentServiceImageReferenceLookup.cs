using ContentService.Sdk.Clients;
using ContentService.Sdk.Models;
using EditorService.Infrastructure.Publishing.GameFrame.Interfaces;

namespace EditorService.Infrastructure.Publishing
{
        /// <summary>
        /// Looks up the games' images in ContentService in one call and returns their picture references.
        /// </summary>
        public sealed class ContentServiceImageReferenceLookup : IImageReferenceLookup
        {
                private readonly IContentServiceImageClient _images;


                /// <summary>
                /// Initializes a new instance of the <see cref="ContentServiceImageReferenceLookup"/> class.
                /// </summary>
                /// <param name="images">ContentService's image client.</param>
                public ContentServiceImageReferenceLookup(IContentServiceImageClient images)
                {
                        this._images = images;
                }


                /// <inheritdoc />
                public async Task<IReadOnlyDictionary<Guid, string>> GetPictureReferencesAsync(IReadOnlyList<Guid> imageIds, CancellationToken cancellationToken)
                {
                        // A game without images needs no call to ContentService.
                        if (imageIds.Count == 0)
                        {
                                return new Dictionary<Guid, string>();
                        }

                        IReadOnlyList<ContentImageResponse> images = await this._images.GetImagesMetadataBatchAsync(
                                imageIds: imageIds,
                                cancellationToken: cancellationToken);

                        return images.ToDictionary(keySelector: image => image.Id, elementSelector: image => image.PictureReference);
                }
        }
}

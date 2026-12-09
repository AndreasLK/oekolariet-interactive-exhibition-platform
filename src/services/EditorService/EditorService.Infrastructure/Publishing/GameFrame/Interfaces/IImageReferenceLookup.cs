namespace EditorService.Infrastructure.Publishing.GameFrame.Interfaces
{
        /// <summary>
        /// Finds the reference a screen uses for an image, "picture.{node}.{guid}".
        /// The game only knows the image's id; ContentService knows which storage node holds it.
        /// </summary>
        public interface IImageReferenceLookup
        {
                /// <summary>
                /// Gets the picture reference for each image.
                /// </summary>
                /// <param name="imageIds">The game's images.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>Each image id with its picture reference. Images ContentService does not know are left out.</returns>
                public Task<IReadOnlyDictionary<Guid, string>> GetPictureReferencesAsync(IReadOnlyList<Guid> imageIds, CancellationToken cancellationToken);
        }
}

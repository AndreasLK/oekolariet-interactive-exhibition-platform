using EditorService.Infrastructure.Publishing.GameFrame.Interfaces;

namespace EditorService.Infrastructure.Tests.TestData
{
        /// <summary>
        /// Gives every image the reference "picture.test.{id}", so the tests need no ContentService.
        /// </summary>
        public sealed class FakeImageReferenceLookup : IImageReferenceLookup
        {
                public Task<IReadOnlyDictionary<Guid, string>> GetPictureReferencesAsync(IReadOnlyList<Guid> imageIds, CancellationToken cancellationToken)
                {
                        IReadOnlyDictionary<Guid, string> references = imageIds.ToDictionary(keySelector: id => id, elementSelector: id => $"picture.test.{id}");

                        return Task.FromResult(result: references);
                }
        }
}

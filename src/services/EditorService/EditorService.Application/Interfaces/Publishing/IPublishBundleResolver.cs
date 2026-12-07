namespace EditorService.Application.Interfaces.Publishing
{
        /// <summary>
        /// Turns the screen document into the package a screen accepts: the document, the template,
        /// the images it uses and a checksum. ContentService does this, because it owns the images and templates.
        /// </summary>
        public interface IPublishBundleResolver
        {
                /// <summary>Builds the package for one game.</summary>
                /// <param name="templateId">The game's template from ContentService, or null for the default look.</param>
                /// <param name="implementationJson">The screen document from IGameSnapshotBuilder.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The package as JSON, ready to send to the screens.</returns>
                public Task<string> ResolveAsync(Guid? templateId, string implementationJson, CancellationToken cancellationToken);
        }
}

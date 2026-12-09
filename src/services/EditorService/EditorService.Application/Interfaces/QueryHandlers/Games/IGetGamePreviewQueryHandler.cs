using EditorService.Facade.DTOs.Games;
using EditorService.Facade.Queries.Games;

namespace EditorService.Application.Interfaces.QueryHandlers.Games
{
        /// <summary>
        /// Gets the screen document for the editor's preview.
        /// </summary>
        public interface IGetGamePreviewQueryHandler
        {
                /// <summary>
                /// Builds the document with the same builder as publishing, so the preview shows what the children will see.
                /// </summary>
                /// <param name="query">The game to preview.</param>
                /// <param name="cancellationToken">Stops the call if the request is cancelled.</param>
                /// <returns>The screen document.</returns>
                public Task<GamePreviewDto> HandleAsync(GetGamePreviewQuery query, CancellationToken cancellationToken);
        }
}

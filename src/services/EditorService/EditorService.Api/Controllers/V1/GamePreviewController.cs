using Asp.Versioning;
using EditorService.Api.Mapper;
using EditorService.Application.Interfaces.QueryHandlers.Games;
using EditorService.Facade.DTOs.Games;
using EditorService.Facade.Queries.Games;
using EditorService.Sdk.Games.Responses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EditorService.Api.Controllers.V1
{
        /// <summary>
        /// The preview of a game: the screen document exactly as a screen gets it, so the editor shows what the children will see.
        /// </summary>
        [ApiController]
        [ApiVersion(version: 1.0)]
        [Route(template: "api/v{version:apiVersion}/games/{gameId:guid}/preview")]
        public sealed class GamePreviewController : EditorControllerBase
        {
                private readonly IGetGamePreviewQueryHandler _getGamePreview;

                /// <summary>
                /// Initializes a new instance of the <see cref="GamePreviewController"/> class.
                /// </summary>
                /// <param name="getGamePreview">Builds the screen document for the preview.</param>
                public GamePreviewController(IGetGamePreviewQueryHandler getGamePreview)
                {
                        this._getGamePreview = getGamePreview;
                }

                /// <summary>
                /// Gets the screen document of one game. Nothing is published, saved or sent; no lock is needed.
                /// </summary>
                /// <remarks>
                /// 200 with the document. Works for drafts too.
                /// 404 when the game does not exist.
                /// </remarks>
                /// <param name="gameId">The game.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The screen document.</returns>
                [HttpGet(template: "")]
                [EndpointSummary(summary: "Henter forhåndsvisning af et spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status200OK)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                public async Task<ActionResult<GamePreviewResponse>> GetGamePreviewAsync(Guid gameId, CancellationToken cancellationToken)
                {
                        GamePreviewDto preview = await this._getGamePreview.HandleAsync(query: new GetGamePreviewQuery(GameId: gameId), cancellationToken: cancellationToken);
                        return this.Ok(value: GameMapper.ToResponse(dto: preview));
                }
        }
}

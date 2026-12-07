using Asp.Versioning;
using EditorService.Api.Mapper;
using EditorService.Application.Interfaces.QueryHandlers.Games;
using EditorService.Facade.DTOs.Statistics;
using EditorService.Facade.Queries.Games;
using EditorService.Sdk.Statistics.Responses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EditorService.Api.Controllers.V1
{
        /// <summary>
        /// The statistics of a game: how the visitors played it and how hard it is.
        /// The numbers live in HighscoreService; the editor gets them through this service (BFF).
        /// </summary>
        [ApiController]
        [ApiVersion(version: 1.0)]
        [Route(template: "api/v{version:apiVersion}/games/{gameId:guid}/statistics")]
        public sealed class GameStatisticsController : EditorControllerBase
        {
                private readonly IGetGameStatisticsQueryHandler _getGameStatistics;

                /// <summary>
                /// Initializes a new instance of the <see cref="GameStatisticsController"/> class.
                /// </summary>
                /// <param name="getGameStatistics">Gets the statistics of a game.</param>
                public GameStatisticsController(IGetGameStatisticsQueryHandler getGameStatistics)
                {
                        this._getGameStatistics = getGameStatistics;
                }

                /// <summary>
                /// Gets the statistics of one game. Every filter is optional; leaving one out means "no limit".
                /// No lock is needed, because nothing is changed.
                /// </summary>
                /// <remarks>
                /// 200 with the statistics. A game nobody has played gives zeros.
                /// 404 when the game does not exist.
                /// 503 when HighscoreService cannot be reached right now. The rest of the editor still works.
                /// </remarks>
                /// <param name="gameId">The game.</param>
                /// <param name="fromUtc">Only plays from this time.</param>
                /// <param name="toUtc">Only plays up to this time.</param>
                /// <param name="minAge">Only players this age or older.</param>
                /// <param name="maxAge">Only players this age or younger.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The statistics.</returns>
                [HttpGet(template: "")]
                [EndpointSummary(summary: "Henter statistik for et spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status200OK)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status503ServiceUnavailable)]
                public async Task<ActionResult<GameStatisticsResponse>> GetGameStatisticsAsync(
                        Guid gameId,
                        [FromQuery] DateTimeOffset? fromUtc,
                        [FromQuery] DateTimeOffset? toUtc,
                        [FromQuery] int? minAge,
                        [FromQuery] int? maxAge,
                        CancellationToken cancellationToken)
                {
                        GetGameStatisticsQuery query = new(GameId: gameId, FromUtc: fromUtc, ToUtc: toUtc, MinAge: minAge, MaxAge: maxAge);
                        GameStatisticsDto statistics = await this._getGameStatistics.HandleAsync(query: query, cancellationToken: cancellationToken);
                        return this.Ok(value: StatisticsMapper.ToResponse(dto: statistics));
                }
        }
}

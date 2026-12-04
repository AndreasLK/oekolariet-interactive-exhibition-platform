using Asp.Versioning;
using EditorService.Api.Mapper;
using EditorService.Application.Interfaces.Queries.Screens;
using EditorService.Facade.DTOs.Screens;
using EditorService.Sdk.Screens.Responses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EditorService.Api.Controllers.V1
{
        /// <summary>
        /// Endpoints for the exhibition screens a game can be published to.
        /// The screens live in ScreenManager; the editor only reads them through this service.
        /// </summary>
        [ApiController]
        [ApiVersion(version: 1.0)]
        [Route(template: "api/v{version:apiVersion}/screens")]
        public sealed class ScreensController : EditorControllerBase
        {
                private readonly IScreenQueries _screenQueries;

                /// <summary>
                /// Initializes a new instance of the <see cref="ScreensController"/> class.
                /// </summary>
                /// <param name="screenQueries">Reads the approved screens.</param>
                public ScreensController(IScreenQueries screenQueries)
                {
                        this._screenQueries = screenQueries;
                }

                /// <summary>
                /// Gets the approved exhibition screens.
                /// When an employee publishes a game, the editor shows this list so they can choose which screens get it.
                /// Pending and revoked screens are left out, because a game may never be sent to them.
                /// Screens that are offline are included: a game sent to them waits until they are back.
                /// </summary>
                /// <remarks>
                /// 200 with the screens (the list can be empty).
                /// 503 when the screens cannot be fetched right now, e.g. because ScreenManager is down or too slow.
                /// The rest of the editor still works.
                /// </remarks>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The approved screens.</returns>
                [HttpGet(template: "")]
                [EndpointSummary(summary: "Henter de godkendte udstillingsskærme")]
                [ProducesResponseType(statusCode: StatusCodes.Status200OK)]
                [ProducesResponseType(statusCode: StatusCodes.Status503ServiceUnavailable)]
                public async Task<ActionResult<IEnumerable<ScreenResponse>>> GetScreensAsync(CancellationToken cancellationToken)
                {
                        IReadOnlyList<ScreenDto> screens = await this._screenQueries.GetApprovedScreensAsync(cancellationToken: cancellationToken);
                        return this.Ok(value: screens.Select(selector: ScreenMapper.ToResponse));
                }
        }
}

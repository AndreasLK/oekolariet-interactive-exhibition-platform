using Asp.Versioning;
using EditorService.Api.Mapper;
using EditorService.Application.Interfaces.CommandHandlers.SortingGames;
using EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryItems;
using EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryRecievers;
using EditorService.Sdk.SortingGames.Requests;
using EditorService.Sdk.SortingGames.Requests.CategoryItems;
using EditorService.Sdk.SortingGames.Requests.CategoryRecievers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using EditorService.Api.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace EditorService.Api.Controllers.V1
{
        /// <summary>
        /// Endpoints for the layout of a sorting game: where categories and items are, how big they are, and how long the game lasts.
        /// The content itself (names, images, explanations) is changed in <see cref="SortingGamesController"/>.
        /// </summary>
        /// <remarks>
        /// All endpoints answer 204 when the change is saved, 400 when a value is not valid or the category/item does not exist,
        /// 404 when the game does not exist, and 409 when the lock token is wrong or someone else saved first.
        /// </remarks>
        [Authorize(Policy = EditorAuthSetup.POLICY_EDIT_DRAFT)]
        [ApiController]
        [ApiVersion(version: 1.0)]
        [Route(template: "api/v{version:apiVersion}/sorting-games/{gameId:guid}")]
        public sealed class SortingGameLayoutController : EditorControllerBase
        {
                private readonly IMoveCategoryReceiverCommandHandler _moveCategoryReceiver;
                private readonly IResizeCategoryReceiverCommandHandler _resizeCategoryReceiver;
                private readonly IResizeCategoryItemCommandHandler _resizeCategoryItem;
                private readonly IChangeSpawnAreaCommandHandler _changeSpawnArea;
                private readonly IChangeSpawnRateCommandHandler _changeSpawnRate;
                private readonly IChangeDurationCommandHandler _changeDuration;

                /// <summary>
                /// Initializes a new instance of the <see cref="SortingGameLayoutController"/> class.
                /// </summary>
                public SortingGameLayoutController(
                        IMoveCategoryReceiverCommandHandler moveCategoryReceiver,
                        IResizeCategoryReceiverCommandHandler resizeCategoryReceiver,
                        IResizeCategoryItemCommandHandler resizeCategoryItem,
                        IChangeSpawnAreaCommandHandler changeSpawnArea,
                        IChangeSpawnRateCommandHandler changeSpawnRate,
                        IChangeDurationCommandHandler changeDuration)
                {
                        this._moveCategoryReceiver = moveCategoryReceiver;
                        this._resizeCategoryReceiver = resizeCategoryReceiver;
                        this._resizeCategoryItem = resizeCategoryItem;
                        this._changeSpawnArea = changeSpawnArea;
                        this._changeSpawnRate = changeSpawnRate;
                        this._changeDuration = changeDuration;
                }

                // ---------- Sorting game ----------

                /// <summary>Changes how long one round of the game lasts.</summary>
                [HttpPut(template: "duration")]
                [EndpointSummary(summary: "Ændrer spilletiden")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                public async Task<ActionResult> ChangeDurationAsync(Guid gameId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, ChangeDurationRequest request, CancellationToken cancellationToken)
                {
                        await this._changeDuration.HandleAsync(command: SortingGameLayoutMapper.ToCommand(request: request, gameId: gameId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                // ---------- Category receivers ----------

                /// <summary>Moves a category to a new place on the screen, e.g. when the employee drags it.</summary>
                [HttpPut(template: "receivers/{receiverId:guid}/position")]
                [EndpointSummary(summary: "Flytter en kategori")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                public async Task<ActionResult> MoveCategoryReceiverAsync(Guid gameId, Guid receiverId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, MoveCategoryReceiverRequest request, CancellationToken cancellationToken)
                {
                        await this._moveCategoryReceiver.HandleAsync(command: SortingGameLayoutMapper.ToCommand(request: request, gameId: gameId, receiverId: receiverId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                /// <summary>Makes a category larger or smaller.</summary>
                [HttpPut(template: "receivers/{receiverId:guid}/scale")]
                [EndpointSummary(summary: "Ændrer størrelsen på en kategori")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                public async Task<ActionResult> ResizeCategoryReceiverAsync(Guid gameId, Guid receiverId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, ResizeCategoryReceiverRequest request, CancellationToken cancellationToken)
                {
                        await this._resizeCategoryReceiver.HandleAsync(command: SortingGameLayoutMapper.ToCommand(request: request, gameId: gameId, receiverId: receiverId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                // ---------- Category items ----------

                /// <summary>Makes an item larger or smaller.</summary>
                [HttpPut(template: "items/{itemId:guid}/scale")]
                [EndpointSummary(summary: "Ændrer størrelsen på et item")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                public async Task<ActionResult> ResizeCategoryItemAsync(Guid gameId, Guid itemId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, ResizeCategoryItemRequest request, CancellationToken cancellationToken)
                {
                        await this._resizeCategoryItem.HandleAsync(command: SortingGameLayoutMapper.ToCommand(request: request, gameId: gameId, itemId: itemId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                /// <summary>Moves or resizes the area where an item appears.</summary>
                [HttpPut(template: "items/{itemId:guid}/spawn-area")]
                [EndpointSummary(summary: "Ændrer området hvor et item dukker op")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                public async Task<ActionResult> ChangeSpawnAreaAsync(Guid gameId, Guid itemId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, ChangeSpawnAreaRequest request, CancellationToken cancellationToken)
                {
                        await this._changeSpawnArea.HandleAsync(command: SortingGameLayoutMapper.ToCommand(request: request, gameId: gameId, itemId: itemId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                /// <summary>Changes how often an item appears, e.g. 3 times every 10 seconds.</summary>
                [HttpPut(template: "items/{itemId:guid}/spawn-rate")]
                [EndpointSummary(summary: "Ændrer hvor ofte et item dukker op")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                public async Task<ActionResult> ChangeSpawnRateAsync(Guid gameId, Guid itemId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, ChangeSpawnRateRequest request, CancellationToken cancellationToken)
                {
                        await this._changeSpawnRate.HandleAsync(command: SortingGameLayoutMapper.ToCommand(request: request, gameId: gameId, itemId: itemId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }
        }
}

using EditorService.Api.Mapper;
using EditorService.Application.Interfaces.CommandHandlers.Games;
using EditorService.Facade.DTOs.Games;
using EditorService.Sdk.Games.Requests;
using EditorService.Sdk.Games.Responses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Asp.Versioning;
using EditorService.Application.Interfaces.Queries.Games;
using EditorService.Facade.Commands.Games;
using EditorService.Api.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace EditorService.Api.Controllers.V1
{
        /// <summary>
        /// Endpoints for creating and editing games.
        ///
        /// </summary>
        [ApiController]
        // API version (the contract): only changes on a breaking change, then a new V2 controller is added next to this one.
        // The service version (e.g. 0.1.0) is set in <Version> in EditorService.Api.csproj and changes with every release.
        [ApiVersion(version: 1.0)]
        [Route(template: "api/v{version:apiVersion}/games")]
        public sealed class GamesController : EditorControllerBase
        {
                private readonly ICreateSortingGameCommandHandler _createSortingGame;
                private readonly IRenameGameCommandHandler _renameGame;
                private readonly IUpdateGameTemplateCommandHandler _updateGameTemplate;
                private readonly IChangeScreenFormatCommandHandler _changeScreenFormat;
                private readonly IChangeBackgroundImageCommandHandler _changeBackgroundImage;
                private readonly IPublishGameCommandHandler _publishGame;
                private readonly IDeleteGameCommandHandler _deleteGame;
                private readonly IGameQueries _gameQueries;


                /// <summary>
                /// Initializes a new instance of the <see cref="GamesController"/> class.
                /// </summary>
                /// <param name="createSortingGame">Creates sorting games.</param>
                /// <param name="renameGame">Renames games.</param>
                /// <param name="updateGameTemplate">Updates game templates.</param>
                /// <param name="changeScreenFormat">Changes the screen format of games.</param>
                /// <param name="changeBackgroundImage">Sets or clears the optional background image of games.</param>
                /// <param name="publishGame">Publishes games.</param>
                /// <param name="deleteGame">Deletes games.</param>
                /// <param name="gameQueries">Provides queries for retrieving game information.</param>
                public GamesController(ICreateSortingGameCommandHandler createSortingGame,
                                       IRenameGameCommandHandler renameGame, IUpdateGameTemplateCommandHandler updateGameTemplate,
                                       IChangeScreenFormatCommandHandler changeScreenFormat,
                                       IChangeBackgroundImageCommandHandler changeBackgroundImage,
                                       IPublishGameCommandHandler publishGame,
                                       IDeleteGameCommandHandler deleteGame, IGameQueries gameQueries)
                {
                        this._createSortingGame = createSortingGame;
                        this._renameGame = renameGame;
                        this._updateGameTemplate = updateGameTemplate;
                        this._changeScreenFormat = changeScreenFormat;
                        this._changeBackgroundImage = changeBackgroundImage;
                        this._publishGame = publishGame;
                        this._deleteGame = deleteGame;
                        this._gameQueries = gameQueries;
                }

                [HttpGet(template: "")]
                [EndpointSummary(summary: "Henter alle spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status200OK)]
                public async Task<ActionResult<IEnumerable<GameResponse>>> GetAllGamesAsync(CancellationToken cancellationToken)
                {
                        IReadOnlyList<GameDto> games = await this._gameQueries.GetAllAsync(cancellationToken: cancellationToken);
                        return this.Ok(value: games.Select(selector: GameMapper.ToResponse));
                }


                /// <summary>
                /// Gets a game by its identifier.
                /// When an employee opens a game in the editor, this endpoint loads it.
                /// It only reads, so it goes through the queries and not through the domain.
                /// </summary>
                /// <remarks>
                /// 200 when the game is found. 404 when the game does not exist.
                /// </remarks>
                /// <param name="gameId">The unique identifier of the game.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The game when found; otherwise a not-found response.</returns>
                [HttpGet(template: "{gameId:guid}")]
                [EndpointSummary(summary: "Henter et spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status200OK)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                public async Task<ActionResult<GameResponse>> GetGameAsync(Guid gameId, CancellationToken cancellationToken)
                {
                        GameDto? game = await this._gameQueries.GetByIdAsync(id: gameId, cancellationToken: cancellationToken);

                        // No game with that id: 404. Otherwise: 200 with the game.
                        return game is null
                                ? this.NotFound()
                                : this.Ok(value: GameMapper.ToResponse(dto: game));
                }

                /// <summary>
                /// Creates a new sorting game as a draft.
                ///When an employee clicks "New sorting game",
                ///CreateSortingGame only covers the very first moment: the game comes into existence,
                ///so there is something to work on. Everything else (receivers, items, images, theme, publishing)
                ///is handled by its own handlers afterwards.
                /// </summary>
                /// <param name="request">The request containing the sorting game's creation details.</param>
                /// <param name="cancellationToken">The token that cancels the operation.</param>
                /// <returns>The created sorting game.</returns>
                [Authorize(Policy = EditorAuthSetup.POLICY_CREATE_GAME)]
                [HttpPost(template: "sorting")]
                [EndpointSummary(summary: "Opretter et nyt sorteringsspil som kladde")]
                [ProducesResponseType(statusCode: StatusCodes.Status201Created)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                public async Task<ActionResult<GameResponse>> CreateSortingGameAsync(CreateSortingGameRequest request, CancellationToken cancellationToken)
                {
                        GameDto game = await this._createSortingGame.HandleAsync(command: GameMapper.ToCommand(request: request, actorId: this.ActorId), cancellationToken: cancellationToken);

                        // Builds the Location header from the route of GetGameAsync, so the URL follows the API version.
                        return this.CreatedAtAction(
                                actionName: nameof(this.GetGameAsync),
                                routeValues: new { gameId = game.Id },
                                value: GameMapper.ToResponse(dto: game));
                }

                /// <summary>
                /// Changes template requests to a game. The game must be in draft, and the actor must have the edit lock.
                /// </summary>
                /// <param name="gameId">Unikt id for det spil, der skal opdateres.</param>
                /// <param name="request">De opdaterede oplysninger for spillet.</param>
                /// <param name="cancellationToken">Token der annullerer operationen.</param>
                /// <returns>Spillet med de opdaterede oplysninger eller en status, der angiver at spillet ikke blev fundet.</returns>
                [Authorize(Policy = EditorAuthSetup.POLICY_EDIT_DRAFT)]
                [HttpPut(template: "{gameId:guid}/title")]
                [EndpointSummary(summary: "Opdaterer et eksisterende spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status200OK)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                [ProducesResponseType(statusCode: StatusCodes.Status423Locked)]
                public async Task<ActionResult<GameResponse>> RenameGameAsync(Guid gameId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, RenameGameRequest request, CancellationToken cancellationToken)
                {
                        GameDto game = await this._renameGame.HandleAsync(command: GameMapper.ToCommand(request: request, gameId: gameId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.Ok(value: GameMapper.ToResponse(dto: game));
                }

                /// <summary>
                /// Changes the template of a game.
                /// When an employee picks a layout for the game, this endpoint saves the choice.
                /// The game must be in draft, and the employee must hold the edit lock,
                /// so two people cannot change the same game at the same time.
                /// Nothing is sent back, because the frontend already knows which template it chose.
                /// </summary>
                /// <remarks>
                /// 204 when the template is changed. 400 when the template id is not valid.
                /// 404 when the game does not exist. 409 when the lock token is wrong or the game was saved by someone else in the meantime.
                /// 423 when another employee holds the lock.
                /// </remarks>
                /// <param name="gameId">The unique identifier of the game.</param>
                /// <param name="lockToken">The edit lock token from the X-Lock-Token header.</param>
                /// <param name="request">The new template.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>No content when the template is changed.</returns>
                [Authorize(Policy = EditorAuthSetup.POLICY_EDIT_DRAFT)]
                [HttpPut(template: "{gameId:guid}/template")]
                [EndpointSummary(summary: "Opdaterer et eksisterende spil med en ny skabelon")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                [ProducesResponseType(statusCode: StatusCodes.Status423Locked)]
                public async Task<ActionResult> UpdateGameTemplateAsync(Guid gameId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, [FromBody] UpdateGameTemplateRequest request, CancellationToken cancellationToken)
                {
                        await this._updateGameTemplate.HandleAsync(command: GameMapper.ToCommand(request: request, gameId: gameId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                /// <summary>
                /// Changes the shape of the screen a game is made for.
                /// When an employee makes a game for a standing or square screen, this endpoint saves the choice.
                /// Positions stay the same, because they are in percent. The employee must hold the edit lock.
                /// Nothing is sent back; the editor loads the game again.
                /// </summary>
                /// <remarks>
                /// 204 when the format is changed. 400 when the format is not one of "Landscape16x9", "Portrait9x16", "Standard4x3" or "Square1x1".
                /// 404 when the game does not exist. 409 when the lock token is wrong or the game was saved by someone else in the meantime.
                /// 423 when another employee holds the lock.
                /// </remarks>
                /// <param name="gameId">The unique identifier of the game.</param>
                /// <param name="lockToken">The edit lock token from the X-Lock-Token header.</param>
                /// <param name="request">The new screen format.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>No content when the format is changed.</returns>
                [Authorize(Policy = EditorAuthSetup.POLICY_EDIT_DRAFT)]
                [HttpPut(template: "{gameId:guid}/screen-format")]
                [EndpointSummary(summary: "Ændrer skærmformatet for et spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                [ProducesResponseType(statusCode: StatusCodes.Status423Locked)]
                public async Task<ActionResult> ChangeScreenFormatAsync(Guid gameId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, [FromBody] ChangeScreenFormatRequest request, CancellationToken cancellationToken)
                {
                        await this._changeScreenFormat.HandleAsync(command: GameMapper.ToCommand(request: request, gameId: gameId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                /// <summary>
                /// Sets or clears the optional background image displayed behind the game playfield.
                /// </summary>
                /// <param name="gameId">The unique identifier of the game.</param>
                /// <param name="lockToken">The edit lock token from the X-Lock-Token header.</param>
                /// <param name="request">The new background image ID, or null to remove it.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>No content when the background image is updated.</returns>
                [Authorize(Policy = EditorAuthSetup.POLICY_EDIT_DRAFT)]
                [HttpPut(template: "{gameId:guid}/background-image")]
                [EndpointSummary(summary: "Ændrer baggrundsbilledet for et spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                [ProducesResponseType(statusCode: StatusCodes.Status423Locked)]
                public async Task<ActionResult> ChangeBackgroundImageAsync(Guid gameId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, [FromBody] ChangeBackgroundImageRequest request, CancellationToken cancellationToken)
                {
                        await this._changeBackgroundImage.HandleAsync(command: GameMapper.ToCommand(request: request, gameId: gameId, lockToken: lockToken, actorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }

                /// <summary>
                /// Publishes a game and sends it to the chosen exhibition screens.
                /// When an employee clicks "Udgiv", the domain first checks that the game is ready:
                /// it must have a template, at least one category receiver and at least one category item.
                /// The employee must hold the edit lock, because publishing changes the game.
                /// The game is saved as published before it is sent, so it stays published even if a screen is down.
                /// The game and the result for each chosen screen are sent back, so the editor can show
                /// the new status and a message for each screen.
                /// </summary>
                /// <remarks>
                /// 200 when the game is published, also if some screens did not get it.
                /// Each screen gets one outcome: Delivered (shows it now), Queued (busy, shown after the round),
                /// Offline, NotApproved, NotFound or Failed (e.g. ScreenManager did not answer).
                /// 400 when the game is not ready to be published, or the list of screens is missing.
                /// 404 when the game does not exist.
                /// 409 when the lock token is wrong or the game was saved by someone else in the meantime.
                /// 423 when another employee holds the lock.
                /// </remarks>
                /// <param name="gameId">The unique identifier of the game to publish.</param>
                /// <param name="lockToken">The edit lock token from the X-Lock-Token header.</param>
                /// <param name="request">The screens to publish to.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The published game and the result for each screen.</returns>
                [Authorize(Policy = EditorAuthSetup.POLICY_PUBLISH_GAME)]
                [HttpPost(template: "{gameId:guid}/publish")]
                [EndpointSummary(summary: "Publicerer et spil og sender det til de valgte skærme")]
                [ProducesResponseType(statusCode: StatusCodes.Status200OK)]
                [ProducesResponseType(statusCode: StatusCodes.Status400BadRequest)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                [ProducesResponseType(statusCode: StatusCodes.Status423Locked)]
                public async Task<ActionResult<PublishResultResponse>> PublishGameAsync(
                        Guid gameId,
                        [FromHeader(Name = "X-Lock-Token")] Guid lockToken,
                        [FromBody] PublishGameRequest request,
                        CancellationToken cancellationToken)
                {
                        PublishGameCommand command = GameMapper.ToCommand(request: request, gameId: gameId, lockToken: lockToken, actorId: this.ActorId);
                        PublishResultDto result = await this._publishGame.HandleAsync(command: command, cancellationToken: cancellationToken);
                        return this.Ok(value: GameMapper.ToResponse(dto: result));
                }

                /// <summary>
                /// Deletes a game.
                /// When an employee removes a game they no longer need, this endpoint deletes it with all its receivers and items.
                /// The employee must hold the edit lock, so a game cannot be deleted while a colleague is working on it.
                /// The actor id is passed on, so we know who deleted the game.
                /// Nothing is sent back, because the game no longer exists.
                /// </summary>
                /// <remarks>
                /// 204 when the game is deleted. 404 when the game does not exist.
                /// 409 when the lock token is wrong. 423 when another employee holds the lock.
                /// </remarks>
                /// <param name="gameId">The unique identifier of the game to delete.</param>
                /// <param name="lockToken">The edit lock token from the X-Lock-Token header.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>No content when the game is deleted.</returns>
                [Authorize(Policy = EditorAuthSetup.POLICY_DELETE_GAME)]
                [HttpDelete(template: "{gameId:guid}")]
                [EndpointSummary(summary: "Sletter et eksisterende spil")]
                [ProducesResponseType(statusCode: StatusCodes.Status204NoContent)]
                [ProducesResponseType(statusCode: StatusCodes.Status404NotFound)]
                [ProducesResponseType(statusCode: StatusCodes.Status409Conflict)]
                [ProducesResponseType(statusCode: StatusCodes.Status423Locked)]
                public async Task<ActionResult> DeleteGameAsync(Guid gameId, [FromHeader(Name = "X-Lock-Token")] Guid lockToken, CancellationToken cancellationToken)
                {
                        await this._deleteGame.HandleAsync(command: new DeleteGameCommand(GameId: gameId, LockToken: lockToken, ActorId: this.ActorId), cancellationToken: cancellationToken);
                        return this.NoContent();
                }
        }
}

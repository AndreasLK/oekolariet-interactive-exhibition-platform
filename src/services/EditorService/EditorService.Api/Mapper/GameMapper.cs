using EditorService.Facade.Commands.Games;
using EditorService.Facade.DTOs.Games;
using EditorService.Sdk.Games.Requests;
using EditorService.Sdk.Games.Responses;

namespace EditorService.Api.Mapper
{
        /// <summary>
        /// Translates between the Sdk (outside) and the Facade (inside).
        /// </summary>
        public static class GameMapper
        {
                /// <summary>Turns the request from the editor into a command for the handler.</summary>
                /// <param name="request">The request from the editor.</param>
                /// <param name="actorId">The logged-in employee.</param>
                /// <returns>The command.</returns>
                public static CreateSortingGameCommand ToCommand(CreateSortingGameRequest request, string actorId)
                {
                        return new CreateSortingGameCommand(Title: request.Title, ActorId: actorId);
                }

                /// <summary>Turns the DTO from the handler into a response for the editor.</summary>
                /// <param name="dto">The DTO from the handler.</param>
                /// <returns>The response.</returns>
                public static GameResponse ToResponse(GameDto dto)
                {
                        return new GameResponse(Id: dto.Id, Title: dto.Title, Type: dto.Type, Status: dto.Status, PublishedAt: dto.PublishedAt);
                }

                /// <summary>Turns a rename request into a command.</summary>
                public static RenameGameCommand ToCommand(RenameGameRequest request, Guid gameId, Guid lockToken, string actorId)
                {
                        return new RenameGameCommand(GameId: gameId, LockToken: lockToken, Title: request.Title, ActorId: actorId);
                }

                /// <summary>Turns a template request into a command.</summary>
                public static UpdateGameTemplateCommand ToCommand(UpdateGameTemplateRequest request, Guid gameId, Guid lockToken, string actorId)
                {
                        return new UpdateGameTemplateCommand(GameId: gameId, LockToken: lockToken, TemplateId: request.TemplateId, ActorId: actorId);
                }

                /// <summary>Turns a screen format request into a command.</summary>
                public static ChangeScreenFormatCommand ToCommand(ChangeScreenFormatRequest request, Guid gameId, Guid lockToken, string actorId)
                {
                        return new ChangeScreenFormatCommand(GameId: gameId, LockToken: lockToken, ScreenFormat: request.ScreenFormat, ActorId: actorId);
                }

                /// <summary>Turns a background image request into a command.</summary>
                public static ChangeBackgroundImageCommand ToCommand(ChangeBackgroundImageRequest request, Guid gameId, Guid lockToken, string actorId)
                {
                        return new ChangeBackgroundImageCommand(GameId: gameId, LockToken: lockToken, BackgroundImageId: request.BackgroundImageId, ActorId: actorId);
                }

                /// <summary>
                /// Turns a publish request into a <see cref="PublishGameCommand"/>, forwarding the optional
                /// <see cref="PublishGameRequest.Force"/> flag so forced updates bypass busy-screen queuing.
                /// </summary>
                public static PublishGameCommand ToCommand(PublishGameRequest request, Guid gameId, Guid lockToken, string actorId)
                {
                        return new PublishGameCommand(
                                GameId: gameId,
                                LockToken: lockToken,
                                ActorId: actorId,
                                ScreenIds: request.ScreenIds,
                                Force: request.Force);
                }

                /// <summary>Turns the publish result from the handler into a response for the editor.</summary>
                public static PublishResultResponse ToResponse(PublishResultDto dto)
                {
                        List<ScreenPublishResultResponse> screens = [];
                        foreach (ScreenPublishResultDto screen in dto.Screens)
                        {
                                screens.Add(item: new ScreenPublishResultResponse(ScreenId: screen.ScreenId, Outcome: screen.Outcome));
                        }

                        return new PublishResultResponse(Game: ToResponse(dto: dto.Game), Screens: screens);
                }

                /// <summary>Turns the preview into the response the editor gets.</summary>
                /// <param name="dto">The preview from the query handler.</param>
                /// <returns>The preview response.</returns>
                public static GamePreviewResponse ToResponse(GamePreviewDto dto)
                {
                        return new GamePreviewResponse { DocumentJson = dto.DocumentJson };
                }
        }
}

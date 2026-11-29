using EditorService.Facade.Commands.SortingGames;
using EditorService.Facade.Commands.SortingGames.CategoryItems;
using EditorService.Facade.Commands.SortingGames.CategoryRecievers;
using EditorService.Sdk.SortingGames.Requests;
using EditorService.Sdk.SortingGames.Requests.CategoryItems;
using EditorService.Sdk.SortingGames.Requests.CategoryRecievers;

namespace EditorService.Api.Mapper
{
        /// <summary>
        /// Translates layout requests from the editor (where things are, how big they are, and how long the game lasts) into commands.
        /// </summary>
        public static class SortingGameLayoutMapper
        {
                /// <summary>Turns a move category request into a command.</summary>
                public static MoveCategoryReceiverCommand ToCommand(MoveCategoryReceiverRequest request, Guid gameId, Guid receiverId, Guid lockToken, string actorId)
                {
                        return new MoveCategoryReceiverCommand(GameId: gameId, CategoryReceiverId: receiverId, LockToken: lockToken, X: request.X, Y: request.Y, ActorId: actorId);
                }

                /// <summary>Turns a resize category request into a command.</summary>
                public static ResizeCategoryReceiverCommand ToCommand(ResizeCategoryReceiverRequest request, Guid gameId, Guid receiverId, Guid lockToken, string actorId)
                {
                        return new ResizeCategoryReceiverCommand(GameId: gameId, CategoryReceiverId: receiverId, LockToken: lockToken, ScalePercent: request.ScalePercent, ActorId: actorId);
                }

                /// <summary>Turns a resize item request into a command.</summary>
                public static ResizeCategoryItemCommand ToCommand(ResizeCategoryItemRequest request, Guid gameId, Guid itemId, Guid lockToken, string actorId)
                {
                        return new ResizeCategoryItemCommand(GameId: gameId, CategoryItemId: itemId, LockToken: lockToken, ScalePercent: request.ScalePercent, ActorId: actorId);
                }

                /// <summary>Turns a change spawn area request into a command.</summary>
                public static ChangeSpawnAreaCommand ToCommand(ChangeSpawnAreaRequest request, Guid gameId, Guid itemId, Guid lockToken, string actorId)
                {
                        return new ChangeSpawnAreaCommand(GameId: gameId, CategoryItemId: itemId, LockToken: lockToken, X: request.X, Y: request.Y, Width: request.Width, Height: request.Height, ActorId: actorId);
                }

                /// <summary>Turns a change spawn rate request into a command.</summary>
                public static ChangeSpawnRateCommand ToCommand(ChangeSpawnRateRequest request, Guid gameId, Guid itemId, Guid lockToken, string actorId)
                {
                        return new ChangeSpawnRateCommand(GameId: gameId, CategoryItemId: itemId, LockToken: lockToken, Count: request.Count, IntervalSeconds: request.IntervalSeconds, ActorId: actorId);
                }

                /// <summary>Turns a change duration request into a command.</summary>
                public static ChangeDurationCommand ToCommand(ChangeDurationRequest request, Guid gameId, Guid lockToken, string actorId)
                {
                        return new ChangeDurationCommand(GameId: gameId, LockToken: lockToken, DurationSeconds: request.DurationSeconds, ActorId: actorId);
                }
        }
}

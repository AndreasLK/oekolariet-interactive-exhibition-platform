using EditorService.Application.Authorization;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EditorService.Api.Authentication;

// Bridges ASP.NET Core authorization and Application-level
// resource access rules before executing a controller action.
public sealed class GameResourceAuthorizationFilter
        : IAsyncActionFilter
{
        private readonly IGameRepository _gameRepository;


        public GameResourceAuthorizationFilter(
                IGameRepository gameRepository)
        {
                this._gameRepository = gameRepository;
        }


        public async Task OnActionExecutionAsync(
                ActionExecutingContext context,
                ActionExecutionDelegate next)
        {
                // Reuse the declared endpoint policies.
                IReadOnlyList<IAuthorizeData> metadata =
                        context.HttpContext.GetEndpoint()?
                                .Metadata.GetOrderedMetadata<IAuthorizeData>()
                        ?? [];

                GameResourceOperation[] operations = metadata
                        .Select(item => ResolveOperation(item.Policy))
                        .OfType<GameResourceOperation>()
                        .Distinct()
                        .ToArray();

                // Endpoints without resource policies need no game lookup.
                if (operations.Length == 0)
                {
                        await next();
                        return;
                }

                // Fail closed when resource authorization is ambiguous.
                if (operations.Length != 1)
                {
                        context.Result = new ForbidResult();
                        return;
                }

                if (!context.ActionArguments.TryGetValue(
                            key: "gameId",
                            value: out object? argument)
                        || argument is not Guid gameId
                        || gameId == Guid.Empty)
                {
                        context.Result = new BadRequestResult();
                        return;
                }

                if (!Guid.TryParse(
                        context.HttpContext.User.FindFirst("sub")?.Value,
                        out Guid actorId))
                {
                        context.Result = new UnauthorizedResult();
                        return;
                }

                // Share the tracked aggregate with the command handler.
                GameEntity? game = await this._gameRepository.GetByIdAsync(
                        id: gameId,
                        cancellationToken: context.HttpContext.RequestAborted);

                if (game is null)
                {
                        context.Result = new NotFoundResult();
                        return;
                }

                // Read effective permissions from the validated JWT.
                HashSet<string> permissions = context.HttpContext.User
                        .FindAll(EditorPermissionNames.CLAIM_TYPE)
                        .Select(claim => claim.Value)
                        .ToHashSet(StringComparer.Ordinal);

                // Delegate resource access decisions to Application.
                bool allowed = GameResourceAccessPolicy.CanAccess(
                        game: game,
                        actorId: actorId,
                        operation: operations[0],
                        permissions: permissions);

                if (!allowed)
                {
                        context.Result = new ForbidResult();
                        return;
                }

                await next();
        }


        private static GameResourceOperation? ResolveOperation(
                string? policy)
        {
                // Map HTTP authorization policies to Application operations.
                return policy switch
                {
                        EditorAuthSetup.POLICY_EDIT_DRAFT =>
                                GameResourceOperation.Edit,

                        EditorAuthSetup.POLICY_PUBLISH_GAME =>
                                GameResourceOperation.Publish,

                        EditorAuthSetup.POLICY_DELETE_GAME =>
                                GameResourceOperation.Delete,

                        EditorAuthSetup.POLICY_ACQUIRE_LOCK =>
                                GameResourceOperation.AcquireLock,

                        EditorAuthSetup.POLICY_RENEW_LOCK =>
                                GameResourceOperation.RenewLock,

                        EditorAuthSetup.POLICY_RELEASE_LOCK =>
                                GameResourceOperation.ReleaseLock,

                        _ => null
                };
        }
}

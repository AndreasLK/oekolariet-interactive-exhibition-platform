using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Publishing;
using EditorService.Application.Interfaces.QueryHandlers.Games;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities;
using EditorService.Facade.DTOs.Games;
using EditorService.Facade.Queries.Games;

namespace EditorService.Application.QueryHandlers.Games
{
        /// <summary>
        /// Builds the screen document for the editor's preview.
        /// No lock is needed and nothing is saved or sent, because the game is only shown.
        /// </summary>
        public sealed class GetGamePreviewQueryHandler : IGetGamePreviewQueryHandler
        {
                private readonly IGameRepository _gameRepository;
                private readonly IGameSnapshotBuilder _snapshotBuilder;

                /// <summary>
                /// Initializes a new instance of the <see cref="GetGamePreviewQueryHandler"/> class.
                /// </summary>
                /// <param name="gameRepository">Gets the game.</param>
                /// <param name="snapshotBuilder">The same builder publishing uses, so preview and screen are the same.</param>
                public GetGamePreviewQueryHandler(IGameRepository gameRepository, IGameSnapshotBuilder snapshotBuilder)
                {
                        this._gameRepository = gameRepository;
                        this._snapshotBuilder = snapshotBuilder;
                }

                /// <inheritdoc/>
                public async Task<GamePreviewDto> HandleAsync(GetGamePreviewQuery query, CancellationToken cancellationToken)
                {
                        // 1. Get the game, or stop with 404 if it does not exist.
                        GameEntity game = await this._gameRepository.GetByIdAsync(id: query.GameId, cancellationToken: cancellationToken)
                                ?? throw new GameNotFoundException(gameId: query.GameId);

                        // 2. Build the document exactly as for publishing, also for a draft.
                        string documentJson = await this._snapshotBuilder.BuildAsync(game: game, cancellationToken: cancellationToken);

                        return new GamePreviewDto { DocumentJson = documentJson };
                }
        }
}

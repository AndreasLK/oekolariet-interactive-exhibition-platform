using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.CommandHandlers.Games;
using EditorService.Application.Interfaces.Publishing;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
using EditorService.Facade.Commands.Games;
using EditorService.Facade.DTOs.Games;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.CommandHandlers.Games
{
        /// <summary>
        /// Publishes a game and sends it to the chosen exhibition screens.
        /// </summary>
        public sealed class PublishGameCommandHandler : IPublishGameCommandHandler
        {
                private readonly IGameRepository _gameRepository;
                private readonly IGameSnapshotBuilder _snapshotBuilder;
                private readonly IPublishBundleResolver _bundleResolver;
                private readonly IScreenPublisher _screenPublisher;
                private readonly TimeProvider _timeProvider;

                /// <summary>
                /// Initializes a new instance of the <see cref="PublishGameCommandHandler"/> class.
                /// </summary>
                /// <param name="gameRepository">Gets and saves games.</param>
                /// <param name="snapshotBuilder">Turns the game into the JSON the screen shows.</param>
                /// <param name="bundleResolver">Resolves the publish bundle for each screen.</param>
                /// <param name="screenPublisher">Sends the game to one screen.</param>
                /// <param name="timeProvider">Gives the current server time.</param>
                public PublishGameCommandHandler(
                        IGameRepository gameRepository,
                        IGameSnapshotBuilder snapshotBuilder,
                        IPublishBundleResolver bundleResolver,
                        IScreenPublisher screenPublisher,
                        TimeProvider timeProvider)
                {
                        this._gameRepository = gameRepository;
                        this._snapshotBuilder = snapshotBuilder;
                        this._bundleResolver = bundleResolver;
                        this._screenPublisher = screenPublisher;
                        this._timeProvider = timeProvider;
                }

                /// <inheritdoc/>
                public async Task<PublishResultDto> HandleAsync(PublishGameCommand command, CancellationToken cancellationToken)
                {
                        // 1. Get the current time. It becomes PublishedAt.
                        DateTimeOffset now = this._timeProvider.GetUtcNow();

                        // 2. Get the game, or stop with 404 if it does not exist.
                        GameEntity game = await this._gameRepository.GetByIdAsync(id: command.GameId, cancellationToken: cancellationToken)
                                ?? throw new GameNotFoundException(gameId: command.GameId);

                        // 3. Publish the game. The domain checks the lock, the template and the content.
                        game.Publish(lockToken: command.LockToken, actorId: command.ActorId, now: now);

                        // 4. Build what the screens get: the frame and the game as JSON, packed by ContentService
                        //    with the template, the images and a checksum. Done before saving, so a failure here
                        //    leaves the game unpublished instead of published but never sent.
                        string documentJson = await this._snapshotBuilder.BuildAsync(game: game, cancellationToken: cancellationToken);
                        string payloadJson = await this._bundleResolver.ResolveAsync(
                                templateId: game.TemplateId,
                                implementationJson: documentJson,
                                cancellationToken: cancellationToken);
                        IReadOnlyList<Guid> imageIds = game.GetImageIds();

                        // 5. Save, so the game is published even if a screen is down.
                        await this._gameRepository.SaveChangesAsync(cancellationToken: cancellationToken);

                        // 6. Send to each chosen screen, one at a time. A failed screen does not stop the others.
                        //    Distinct: the same screen chosen twice only gets the game once.
                        List<ScreenPublishResultDto> screens = [];
                        foreach (Guid screenId in command.ScreenIds.Distinct())
                        {
                                ScreenPublishOutcome outcome = await this._screenPublisher.PublishAsync(
                                        screenId: screenId,
                                        payloadJson: payloadJson,
                                        allowedImageIds: imageIds,
                                        cancellationToken: cancellationToken,
                                        force: command.Force);

                                // The game remembers where it was sent, so the editor can show it later.
                                game.RecordScreenPublication(screenId: screenId, outcome: outcome, now: now);

                                screens.Add(item: new ScreenPublishResultDto
                                {
                                        ScreenId = screenId,
                                        Outcome = outcome.ToString()
                                });
                        }

                        // 7. Save what happened on the screens.
                        await this._gameRepository.SaveChangesAsync(cancellationToken: cancellationToken);

                        // 8. Return the game with its new status, and the result for each screen.
                        return new PublishResultDto
                        {
                                Game = new GameDto
                                {
                                        Id = game.Id,
                                        Title = game.Title,
                                        Type = game.Type.ToString(),
                                        Status = game.Status.ToString(),
                                        PublishedAt = game.PublishedAt
                                },
                                Screens = screens
                        };
                }
        }
}

using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryItems;
using EditorService.Application.Interfaces.Repositories.Games;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.ValueObjects;
using EditorService.Facade.Commands.SortingGames.CategoryItems;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.CommandHandlers.SortingGames.CategoryItems
{
        /// <summary>
        /// Changes how often an item appears.
        /// </summary>
        public sealed class ChangeSpawnRateCommandHandler : IChangeSpawnRateCommandHandler
        {
                private readonly IGameRepository _gameRepository;
                private readonly TimeProvider _timeProvider;

                /// <summary>
                /// Initializes a new instance of the <see cref="ChangeSpawnRateCommandHandler"/> class.
                /// </summary>
                /// <param name="gameRepository">Gets and saves games.</param>
                /// <param name="timeProvider">Gives the current server time.</param>
                public ChangeSpawnRateCommandHandler(IGameRepository gameRepository, TimeProvider timeProvider)
                {
                        this._gameRepository = gameRepository;
                        this._timeProvider = timeProvider;
                }

                /// <inheritdoc/>
                public async Task HandleAsync(ChangeSpawnRateCommand command, CancellationToken cancellationToken)
                {
                        // 1. Get the current time
                        DateTimeOffset now = this._timeProvider.GetUtcNow();

                        // 2. Get the sorting game
                        SortingGameEntity game = await this._gameRepository.GetSortingGameByIdAsync(id: command.GameId, cancellationToken: cancellationToken)
                        ?? throw new GameNotFoundException(gameId: command.GameId);

                        // 3. Build the spawn rate and change it. SpawnRate checks the values, the game checks the lock.
                        SpawnRate spawnRate = new(count: command.Count, intervalSeconds: command.IntervalSeconds);
                        game.ChangeCategoryItemSpawnRate(categoryItemId: command.CategoryItemId, spawnRate: spawnRate, lockToken: command.LockToken, actorId: command.ActorId, now: now);

                        // 4. Save the change
                        await this._gameRepository.SaveChangesAsync(cancellationToken: cancellationToken);
                }
        }
}

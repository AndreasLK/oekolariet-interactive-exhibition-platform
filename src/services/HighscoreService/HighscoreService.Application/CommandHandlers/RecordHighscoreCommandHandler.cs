using HighscoreService.Application.Common;
using HighscoreService.Application.Interfaces;
using HighscoreService.Application.Interfaces.CommandHandlers;
using HighscoreService.Application.Models;
using HighscoreService.Application.Options;
using HighscoreService.Domain.Entities;
using HighscoreService.Domain.Exceptions;
using HighscoreService.Facade.Commands;
using HighscoreService.Facade.Dtos;
using Microsoft.Extensions.Options;

namespace HighscoreService.Application.CommandHandlers
{
        /// <summary>
        /// Validates and records a new highscore entry idempotently, computing its rolling-window rank.
        /// </summary>
        /// <param name="store">Highscore persistence store.</param>
        /// <param name="options">Ranking configuration options.</param>
        /// <param name="timeProvider">Server clock provider.</param>
        public sealed class RecordHighscoreCommandHandler(
                IHighscoreStore store,
                IOptions<RankingOptions> options,
                TimeProvider timeProvider) : IRecordHighscoreCommandHandler
        {
                private const int MIN_ROLLING_WINDOW_HOURS = 1;
                private const int MAX_ROLLING_WINDOW_HOURS = 8760;

                private readonly IHighscoreStore _store = store;
                private readonly RankingOptions _options = options.Value;
                private readonly TimeProvider _timeProvider = timeProvider;

                /// <inheritdoc />
                public async Task<HighscoreDto> HandleAsync(
                        RecordHighscoreCommand command,
                        CancellationToken cancellationToken)
                {
                        if (command.RollingWindowHours.HasValue
                                && (command.RollingWindowHours.Value < MIN_ROLLING_WINDOW_HOURS
                                        || command.RollingWindowHours.Value > MAX_ROLLING_WINDOW_HOURS))
                        {
                                throw new DomainValidationException(
                                        message: $"RollingWindowHours must be between {MIN_ROLLING_WINDOW_HOURS} and {MAX_ROLLING_WINDOW_HOURS}.");
                        }

                        // Generate a UUIDv7 and server UTC timestamp when omitted so retries and failovers stay idempotent.
                        // Prefer the caller's per-game RollingWindowHours (from EditorService) over the global fallback.
                        Guid entryId = command.Id ?? Guid.CreateVersion7();
                        DateTimeOffset playedAtUtc = (command.PlayedAtUtc ?? this._timeProvider.GetUtcNow()).ToUniversalTime();
                        int rollingWindowHours = command.RollingWindowHours ?? this._options.RollingRankingWindowHours;

                        IReadOnlyList<HighscoreItemThrow>? itemThrows = command.ItemThrows is null || command.ItemThrows.Count == 0
                                ? null
                                : [.. command.ItemThrows.Select(item => HighscoreItemThrow.Create(
                                        itemId: item.ItemId,
                                        correct: item.Correct,
                                        wrong: item.Wrong))];

                        HighscoreEntity entity = HighscoreEntity.Create(
                                id: entryId,
                                name: command.Name,
                                age: command.Age,
                                score: command.Score,
                                senderMacAddress: command.SenderMacAddress,
                                gameId: command.GameId,
                                playedAtUtc: playedAtUtc,
                                isTimedOut: command.IsTimedOut,
                                itemThrows: itemThrows);

                        HighscoreInsertOutcome outcome = await this._store.AddIdempotentAsync(
                                entity: entity,
                                rollingRankingWindowHours: rollingWindowHours,
                                cancellationToken: cancellationToken);

                        return HighscoreDtoMapper.ToDto(outcome.Entity);
                }
        }
}


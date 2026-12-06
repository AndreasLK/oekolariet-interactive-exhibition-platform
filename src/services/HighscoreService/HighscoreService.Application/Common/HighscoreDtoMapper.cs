using HighscoreService.Domain.Entities;
using HighscoreService.Domain.Specifications;
using HighscoreService.Facade.Dtos;

namespace HighscoreService.Application.Common
{
        /// <summary>
        /// Maps between <see cref="Domain"/> entities/specifications and <see cref="Facade"/> DTOs.
        /// </summary>
        public static class HighscoreDtoMapper
        {
                /// <summary>
                /// Maps a <see cref="HighscoreEntity"/> to a <see cref="HighscoreDto"/>.
                /// </summary>
                /// <param name="entity">Domain entity.</param>
                /// <returns>Mapped DTO.</returns>
                public static HighscoreDto ToDto(HighscoreEntity entity)
                {
                        IReadOnlyList<ItemThrowDto>? itemThrows = entity.ItemThrows is null || entity.ItemThrows.Count == 0
                                ? null
                                : [.. entity.ItemThrows.Select(item => new ItemThrowDto(
                                        ItemId: item.ItemId,
                                        Correct: item.Correct,
                                        Wrong: item.Wrong))];

                        // Project domain properties directly onto the immutable transport DTO.
                        return new HighscoreDto(
                                Id: entity.Id,
                                Name: entity.Name,
                                Age: entity.Age,
                                Score: entity.Score,
                                SenderMacAddress: entity.SenderMacAddress,
                                GameId: entity.GameId,
                                PlayedAtUtc: entity.PlayedAtUtc,
                                RankingAtTimeOfScoring: entity.RankingAtTimeOfScoring,
                                IsTimedOut: entity.IsTimedOut,
                                IsDeleted: entity.IsDeleted,
                                DeletedAtUtc: entity.DeletedAtUtc,
                                SyncSequence: entity.SyncSequence,
                                ItemThrows: itemThrows);
                }

                /// <summary>
                /// Maps a <see cref="HighscoreQueryDto"/> to a <see cref="HighscoreSpecification"/>.
                /// </summary>
                /// <param name="query">Facade query DTO.</param>
                /// <returns>Domain query specification.</returns>
                public static HighscoreSpecification ToSpecification(HighscoreQueryDto query)
                {
                        // Always exclude soft-deleted rows from public/standard query specifications.
                        return new HighscoreSpecification
                        {
                                GameId = query.GameId,
                                SenderMacAddress = query.SenderMacAddress,
                                FromUtc = query.FromUtc,
                                ToUtc = query.ToUtc,
                                LastHours = query.LastHours,
                                MinAge = query.MinAge,
                                MaxAge = query.MaxAge,
                                IncludeUnnamed = query.IncludeUnnamed,
                                IncludeTimedOut = query.IncludeTimedOut,
                                IncludeDeleted = false,
                                Page = query.Page,
                                PageSize = query.PageSize
                        };
                }

                /// <summary>
                /// Reconstructs a validated <see cref="HighscoreEntity"/> from an incoming sync <see cref="HighscoreDto"/>.
                /// </summary>
                /// <param name="dto">Incoming sync DTO.</param>
                /// <returns>Validated domain entity.</returns>
                public static HighscoreEntity ToDomainEntityForSync(HighscoreDto dto)
                {
                        IReadOnlyList<HighscoreItemThrow>? itemThrows = dto.ItemThrows is null || dto.ItemThrows.Count == 0
                                ? null
                                : [.. dto.ItemThrows.Select(item => HighscoreItemThrow.Create(
                                        itemId: item.ItemId,
                                        correct: item.Correct,
                                        wrong: item.Wrong))];

                        // Re-validate all domain invariants when hydrating entries received over sync.
                        HighscoreEntity entity = HighscoreEntity.Create(
                                id: dto.Id,
                                name: dto.Name,
                                age: dto.Age,
                                score: dto.Score,
                                senderMacAddress: dto.SenderMacAddress,
                                gameId: dto.GameId,
                                playedAtUtc: dto.PlayedAtUtc,
                                isTimedOut: dto.IsTimedOut,
                                rankingAtTimeOfScoring: dto.RankingAtTimeOfScoring,
                                itemThrows: itemThrows);

                        // Preserve soft-delete state so tombstoned records remain deleted locally.
                        if (dto.IsDeleted && dto.DeletedAtUtc.HasValue)
                        {
                                entity.MarkDeleted(dto.DeletedAtUtc.Value);
                        }

                        return entity;
                }
        }
}


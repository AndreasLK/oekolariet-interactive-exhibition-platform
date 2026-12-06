using EditorService.Application.Interfaces.Publishing;
using EditorService.Domain.Entities;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Common;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace EditorService.Infrastructure.Publishing
{
        /// <summary>
        /// Turns a sorting game into JSON for the screen.
        /// TEMPORARY FORMAT: the game's own data. It is replaced by the screen's real format
        /// (ALKsPersonalUI JsonUiDocument) when that is agreed; only this class changes then.
        /// </summary>
        public sealed class SortingGameSnapshotBuilder : IGameSnapshotBuilder
        {
                /// <inheritdoc/>
                public string Build(GameEntity game)
                {
                        // Only sorting games have a snapshot format so far. Other game types stop here,
                        // so we never send a half-built game to a screen.
                        if (game is not SortingGameEntity sortingGame)
                        {
                                throw new NotSupportedException(message: $"Snapshots for {game.Type} are not supported yet.");
                        }

                        // The receivers (bins): where they stand on the stage, how big they are and how they look.
                        // Position and scale are in percent, so the game fits any screen size.
                        List<object> receivers = [];
                        foreach (CategoryReceiverEntity receiver in sortingGame.CategoryReceivers)
                        {
                                receivers.Add(item: new
                                {
                                        receiver.Id,
                                        receiver.Name,
                                        receiver.Color,
                                        receiver.ImageId,
                                        PositionX = receiver.Position.X,
                                        PositionY = receiver.Position.Y,
                                        ScalePercent = receiver.Scale.Percent
                                });
                        }

                        // The items the player sorts: which receiver they belong to, where they appear
                        // (spawn area) and how often (spawn rate). The explanation is shown after a wrong answer.
                        List<object> items = [];
                        foreach (CategoryItemEntity item in sortingGame.CategoryItems)
                        {
                                items.Add(item: new
                                {
                                        item.Id,
                                        item.Name,
                                        item.Explanation,
                                        item.ImageId,
                                        item.CategoryReceiverId,
                                        ScalePercent = item.Scale.Percent,
                                        SpawnArea = new { item.SpawnArea.X, item.SpawnArea.Y, item.SpawnArea.Width, item.SpawnArea.Height },
                                        SpawnCount = item.SpawnRate.Count,
                                        SpawnIntervalSeconds = item.SpawnRate.IntervalSeconds
                                });
                        }

                        // The whole game in one object. Version is the time the game was published,
                        // the same value we store per screen, so we can see which version a screen runs.
                        var snapshot = new
                        {
                                GameId = sortingGame.Id,
                                sortingGame.Title,
                                Version = sortingGame.PublishedAt,
                                // The stage's look from ContentService, or null for the default look.
                                sortingGame.TemplateId,
                                // The shape of the screen the game is made for, e.g. "Portrait9x16".
                                // A screen with another shape shows the game with black edges.
                                ScreenFormat = sortingGame.ScreenFormat.ToString(),
                                sortingGame.DurationSeconds,
                                Receivers = receivers,
                                Items = items,
                                // The scoring rules, so the screen counts exactly like the editor and the statistics.
                                MaxScore = sortingGame.CalculateMaxScore(),
                                PointsPerCorrectItem = DomainConstants.POINTS_PER_CORRECT_ITEM,
                                PointsPerWrongItem = DomainConstants.POINTS_PER_WRONG_ITEM,
                                NoSpawnSecondsAtEnd = DomainConstants.NO_SPAWN_SECONDS_AT_END,
                        };

                        // Anonymous objects keep the format in this one class. When the real screen format
                        // is agreed, only this method changes; the handler and the domain stay the same.
                        return JsonSerializer.Serialize(value: snapshot);
                }
        }
}

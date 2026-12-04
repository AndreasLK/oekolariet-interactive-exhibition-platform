using EditorService.Application.Interfaces.Publishing;
using EditorService.Domain.Entities;
using EditorService.Domain.Entities.SortingGames;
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
                        if (game is not SortingGameEntity sortingGame)
                        {
                                throw new NotSupportedException(message: $"Snapshots for {game.Type} are not supported yet.");
                        }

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

                        var snapshot = new
                        {
                                GameId = sortingGame.Id,
                                sortingGame.Title,
                                Version = sortingGame.PublishedAt,
                                sortingGame.DurationSeconds,
                                Receivers = receivers,
                                Items = items
                        };

                        return JsonSerializer.Serialize(value: snapshot);
                }
        }
}

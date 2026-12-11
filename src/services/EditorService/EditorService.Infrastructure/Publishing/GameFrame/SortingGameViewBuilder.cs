using EditorService.Domain.Common;
using EditorService.Domain.Entities;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Domain.Enums;
using EditorService.Infrastructure.Publishing.GameFrame.Interfaces;
using EditorService.Infrastructure.Publishing.ScreenDocuments;
using EditorService.Infrastructure.Publishing.ScreenDocuments.Factories;
using EditorService.Infrastructure.Publishing.ScreenDocuments.SortingGames;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// Builds the sorting game's view: one ALKsPersonalUI SortingGame node, in a column that fills the frame.
        /// The node writes "score" and "itemThrows" to the state and then fires "completed",
        /// where the frame's actions take over.
        /// </summary>
        public sealed class SortingGameViewBuilder : IGameViewBuilder
        {
                /// <inheritdoc />
                public GameType GameType => GameType.SortingGame;

                /// <inheritdoc />
                public UiNode Build(GameEntity game, IReadOnlyList<UiAction> onCompleted, IReadOnlyDictionary<Guid, string> pictureReferences)
                {
                        if (game is not SortingGameEntity sortingGame)
                        {
                                throw new ArgumentException(message: $"Expected a sorting game, got {game.Type}.", paramName: nameof(game));
                        }

                        // The bins: where they stand and how they look.
                        List<SortingGameTarget> targets = sortingGame.CategoryReceivers
                                .Select(selector: receiver => new SortingGameTarget
                                {
                                        Id = receiver.Id.ToString(),
                                        Name = receiver.Name,
                                        Color = receiver.Color,
                                        // Use the uploaded picture when the user chose one; otherwise send the default tinted bin SVG so screens match the editor stage.
                                        Image = receiver.ImageId is Guid receiverImageId
                                                ? pictureReferences.GetValueOrDefault(key: receiverImageId)
                                                : DefaultBinSvgUriBuilder.Build(color: receiver.Color),
                                        XPercent = receiver.Position.X,
                                        YPercent = receiver.Position.Y,
                                        ScalePercent = receiver.Scale.Percent
                                })
                                .ToList();

                        // The items: which bin they belong in, where they appear and how often.
                        List<SortingGameItem> items = sortingGame.CategoryItems
                                .Select(selector: item => new SortingGameItem
                                {
                                        Id = item.Id.ToString(),
                                        Name = item.Name,
                                        Explanation = item.Explanation,
                                        Image = item.ImageId is Guid itemImageId ? pictureReferences.GetValueOrDefault(key: itemImageId) : null,
                                        TargetId = item.CategoryReceiverId.ToString(),
                                        ScalePercent = item.Scale.Percent,
                                        SpawnXPercent = item.SpawnArea.X,
                                        SpawnYPercent = item.SpawnArea.Y,
                                        SpawnWidthPercent = item.SpawnArea.Width,
                                        SpawnHeightPercent = item.SpawnArea.Height,
                                        SpawnCount = item.SpawnRate.Count,
                                        SpawnIntervalSeconds = item.SpawnRate.IntervalSeconds
                                })
                                .ToList();

                        // Apply the optional game background image directly onto the SortingGame playfield surface.
                        Dictionary<string, string>? gameStyle = null;
                        if (sortingGame.BackgroundImageId is Guid backgroundImageId
                                && pictureReferences.TryGetValue(key: backgroundImageId, value: out string? backgroundPictureReference)
                                && !string.IsNullOrWhiteSpace(value: backgroundPictureReference))
                        {
                                gameStyle = new Dictionary<string, string>
                                {
                                        ["BackgroundImage"] = backgroundPictureReference,
                                        ["BackgroundSize"] = "cover",
                                        ["BackgroundPosition"] = "center",
                                        ["BackgroundRepeat"] = "no-repeat"
                                };
                        }

                        // The scoring rules come from the domain, so the screen counts exactly like the editor and the statistics.
                        UiNode gameNode = new()
                        {
                                Type = "SortingGame",
                                Props = new Dictionary<string, string>
                                {
                                        ["DurationSeconds"] = sortingGame.DurationSeconds.ToString(provider: CultureInfo.InvariantCulture),
                                        ["NoSpawnSecondsAtEnd"] = DomainConstants.NO_SPAWN_SECONDS_AT_END.ToString(provider: CultureInfo.InvariantCulture),
                                        ["PointsPerCorrect"] = DomainConstants.POINTS_PER_CORRECT_ITEM.ToString(provider: CultureInfo.InvariantCulture),
                                        ["WrongPenaltyPoints"] = DomainConstants.POINTS_PER_WRONG_ITEM.ToString(provider: CultureInfo.InvariantCulture)
                                },
                                Style = gameStyle,
                                Data = new SortingGameData { Targets = targets, Items = items },
                                Events = new Dictionary<string, IReadOnlyList<UiAction>>
                                {
                                        ["completed"] = onCompleted
                                }
                        };

                        // SortingGame fills its parent with height: 100%, but the frame's ViewOutlet has no height of its own.
                        // The column grows to fill the frame, so the game gets the whole screen.
                        return UiNodeFactory.Column(gap: "0", style: GameFrameStyles.GAME_AREA, children: [gameNode]);
                }
        }
}

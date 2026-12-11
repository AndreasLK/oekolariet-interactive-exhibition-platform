using System;
using System.Collections.Generic;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Infrastructure.Publishing.GameFrame;
using EditorService.Infrastructure.Publishing.ScreenDocuments;
using EditorService.Infrastructure.Publishing.ScreenDocuments.SortingGames;
using EditorService.Infrastructure.Tests.TestData;

namespace EditorService.Infrastructure.Tests.Publishing.GameFrame
{
        /// <summary>
        /// Tests that <see cref="SortingGameViewBuilder"/> emits the default tinted bin SVG
        /// when a receiver has no custom image and preserves uploaded image references when set.
        /// </summary>
        public sealed class SortingGameViewBuilderTests
        {
                private readonly SortingGameViewBuilder _builder = new();

                /// <summary>
                /// A bin without an uploaded image still gets the wheeled bin SVG tinted with its category color.
                /// </summary>
                [Fact]
                public void Build_ReceiverWithoutImage_UsesDefaultTintedBinSvgDataUri()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();
                        CategoryReceiverEntity receiver = game.CategoryReceivers[0];

                        // Act
                        UiNode view = this._builder.Build(game: game, onCompleted: [], pictureReferences: new Dictionary<Guid, string>());
                        UiNode sortingNode = Assert.IsType<UiNode>(@object: view.Children![0]);
                        SortingGameData data = Assert.IsType<SortingGameData>(@object: sortingNode.Data);

                        // Assert
                        SortingGameTarget target = Assert.Single(collection: data.Targets);
                        Assert.NotNull(@object: target.Image);
                        Assert.StartsWith(expectedStartString: "data:image/svg+xml;utf8,", actualString: target.Image);

                        string decodedSvg = Uri.UnescapeDataString(stringToUnescape: target.Image["data:image/svg+xml;utf8,".Length..]);
                        string expectedColor = receiver.Color ?? "#6B7280";
                        Assert.Contains(expectedSubstring: $"fill=\"{expectedColor}\"", actualString: decodedSvg);
                }

                /// <summary>
                /// When the user uploads/selects a custom image for a bin, its ContentService picture reference overrides the default SVG.
                /// </summary>
                [Fact]
                public void Build_ReceiverWithCustomImage_UsesResolvedPictureReference()
                {
                        // Arrange
                        Guid imageId = Guid.NewGuid();
                        string expectedReference = $"picture.node1.{imageId:D}";

                        SortingGameEntity game = SortingGameEntity.Create(title: "Affaldsspil", actorId: GameFactory.ACTOR, now: GameFactory.NOW);
                        Guid lockToken = game.AcquireLock(holderName: GameFactory.ACTOR, deviceName: "PC1", now: GameFactory.NOW);
                        game.AddCategoryReceiver(
                                name: "Madaffald",
                                color: "#2a7",
                                imageId: imageId,
                                lockToken: lockToken,
                                actorId: GameFactory.ACTOR,
                                now: GameFactory.NOW);

                        Dictionary<Guid, string> pictures = new()
                        {
                                [imageId] = expectedReference
                        };

                        // Act
                        UiNode view = this._builder.Build(game: game, onCompleted: [], pictureReferences: pictures);
                        UiNode sortingNode = Assert.IsType<UiNode>(@object: view.Children![0]);
                        SortingGameData data = Assert.IsType<SortingGameData>(@object: sortingNode.Data);

                        // Assert
                        SortingGameTarget target = Assert.Single(collection: data.Targets);
                        Assert.Equal(expected: expectedReference, actual: target.Image);
                }

                /// <summary>
                /// When a game has a background image, <see cref="SortingGameEntity.GetImageIds"/> includes it and
                /// <see cref="SortingGameViewBuilder"/> emits <c>BackgroundImage</c> cover styling on the <c>SortingGame</c> node.
                /// </summary>
                [Fact]
                public void Build_GameWithBackgroundImage_IncludesBackgroundImageStyleAndImageId()
                {
                        // Arrange
                        Guid backgroundImageId = Guid.NewGuid();
                        string expectedReference = $"picture.node1.{backgroundImageId:D}";

                        SortingGameEntity game = SortingGameEntity.Create(title: "Baggrundsspil", actorId: GameFactory.ACTOR, now: GameFactory.NOW);
                        Guid lockToken = game.AcquireLock(holderName: GameFactory.ACTOR, deviceName: "PC1", now: GameFactory.NOW);
                        game.ChangeBackgroundImage(backgroundImageId: backgroundImageId, lockToken: lockToken, actorId: GameFactory.ACTOR, now: GameFactory.NOW);

                        Dictionary<Guid, string> pictures = new()
                        {
                                [backgroundImageId] = expectedReference
                        };

                        // Act
                        UiNode view = this._builder.Build(game: game, onCompleted: [], pictureReferences: pictures);
                        UiNode sortingNode = Assert.IsType<UiNode>(@object: view.Children![0]);

                        // Assert
                        Assert.Contains(expected: backgroundImageId, collection: game.GetImageIds());
                        Assert.NotNull(@object: sortingNode.Style);
                        Assert.Equal(expected: expectedReference, actual: sortingNode.Style["BackgroundImage"]);
                        Assert.Equal(expected: "cover", actual: sortingNode.Style["BackgroundSize"]);
                        Assert.Equal(expected: "center", actual: sortingNode.Style["BackgroundPosition"]);
                        Assert.Equal(expected: "no-repeat", actual: sortingNode.Style["BackgroundRepeat"]);
                }
        }
}

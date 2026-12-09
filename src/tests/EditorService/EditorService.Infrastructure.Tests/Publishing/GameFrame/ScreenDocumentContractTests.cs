using ALKsPersonalUI.Games;
using ALKsPersonalUI.Json;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Infrastructure.Publishing.GameFrame;
using EditorService.Infrastructure.Tests.TestData;
using System.Text.Json;

namespace EditorService.Infrastructure.Tests.Publishing.GameFrame
{
        /// <summary>
        /// Contract tests: the JSON EditorService builds is read with ALKsPersonalUI's own reader,
        /// exactly as the screen reads it. If our records and the library drift apart, these tests fail
        /// here instead of on a screen at Økolariet.
        /// </summary>
        public class ScreenDocumentContractTests
        {
                // Images get "picture.test.{id}" instead of a real reference from ContentService.
                private readonly GameFrameBuilder _builder = new(gameViewBuilders: [new SortingGameViewBuilder()], imageReferences: new FakeImageReferenceLookup());

                /// <summary>
                /// The screen can read the whole document. The library rejects unknown action types and
                /// operators, so a misspelled "hostCommand" or "isNotEmpty" fails this test.
                /// </summary>
                [Fact]
                public async Task Build_SortingGame_ScreenCanReadDocument()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        string json = await this._builder.BuildAsync(game: game, cancellationToken: TestContext.Current.CancellationToken);
                        JsonUiDocument? document = JsonUiDocument.FromJson(json: json);

                        // Assert
                        // Three stateless views: highscore (start/post-game), player entry, and game.
                        const int EXPECTED_VIEW_COUNT = 3;
                        Assert.NotNull(@object: document);
                        Assert.Equal(expected: GameFrameViews.HIGHSCORE, actual: document.InitialView);
                        Assert.Equal(expected: EXPECTED_VIEW_COUNT, actual: document.Views!.Count);
                        Assert.Equal(expected: "KioskShell", actual: document.Shell!.Type);
                        Assert.Equal(expected: JsonUiActionType.ResetSession, actual: document.Shell.Events!["idleTimeout"][0].Type);
                }

                /// <summary>
                /// The game's data has the names ALKsPersonalUI's SortingGame expects, so the library's own records
                /// can read the bins and items, each item points to its bin, and the item's image is the picture reference.
                /// </summary>
                [Fact]
                public async Task Build_SortingGame_GameDataMatchesLibraryRecords()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        string json = await this._builder.BuildAsync(game: game, cancellationToken: TestContext.Current.CancellationToken);
                        JsonUiNode gameNode = JsonUiDocument.FromJson(json: json)!.Views![GameFrameViews.GAME].Children![0];

                        JsonElement data = gameNode.Data!.Value;
                        List<SortingTarget> targets = data.GetProperty(propertyName: "targets").Deserialize<List<SortingTarget>>(options: JsonUiDefaults.ReadOptions)!;
                        List<SortingItemDefinition> items = data.GetProperty(propertyName: "items").Deserialize<List<SortingItemDefinition>>(options: JsonUiDefaults.ReadOptions)!;

                        // Assert
                        Assert.Equal(expected: "SortingGame", actual: gameNode.Type);

                        SortingTarget target = Assert.Single(collection: targets);
                        SortingItemDefinition item = Assert.Single(collection: items);

                        Assert.Equal(expected: "Madaffald", actual: target.Name);
                        Assert.Equal(expected: "Bananskræl", actual: item.Name);
                        Assert.Equal(expected: target.Id, actual: item.TargetId);

                        // The item's image is sent as the reference ScreenServer rewrites to a local file.
                        Assert.Equal(expected: $"picture.test.{GameFactory.ITEM_IMAGE_ID}", actual: item.Image);
                }
        }
}

using EditorService.Domain.Common;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Infrastructure.Publishing.GameFrame;
using EditorService.Infrastructure.Publishing.ScreenDocuments;
using EditorService.Infrastructure.Tests.TestData;

namespace EditorService.Infrastructure.Tests.Publishing.GameFrame
{
        /// <summary>
        /// Tests that the frame follows the decisions: five views, start on highscore,
        /// the leaderboard rules in the start state, reset after 2 minutes, and no half-built games.
        /// The tests read the records from BuildDocument, not the JSON text.
        /// </summary>
        public class GameFrameBuilderTests
        {
                // The builder as it is set up in production, but with images looked up without ContentService.
                private readonly GameFrameBuilder _builder = new(gameViewBuilders: [new SortingGameViewBuilder()], imageReferences: new FakeImageReferenceLookup());

                // These tests are about the frame, not the images, so no image references are needed.
                private readonly Dictionary<Guid, string> _noPictures = [];

                /// <summary>
                /// A missing view would leave the screen stuck when a button navigates to it.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_HasAllFiveViews()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);

                        // Assert
                        // Both lists are sorted, so the test checks which views exist, not their order.
                        string[] expectedViews = [GameFrameViews.HIGHSCORE, GameFrameViews.PLAYER, GameFrameViews.GAME, GameFrameViews.RESULT, GameFrameViews.SAME_PLAYER];

                        Assert.Equal(expected: expectedViews.Order(), actual: document.Views.Keys.Order());
                }

                /// <summary>
                /// The frame always starts on the highscore view, and resetSession brings it back there.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_StartsOnHighscore()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);

                        // Assert
                        Assert.Equal(expected: GameFrameViews.HIGHSCORE, actual: document.InitialView);
                }

                /// <summary>
                /// ScreenServer sends these values with FetchLeaderboard and SubmitScore,
                /// so the list shows the top 10 of the last 3 hours for this game.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_StartStateHasFrameRules()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);

                        // Assert
                        Assert.Equal(expected: game.Id.ToString(), actual: document.InitialState[GameFrameStateKeys.GAME_ID]);
                        Assert.Equal(expected: DomainConstants.LEADERBOARD_SIZE, actual: document.InitialState[GameFrameStateKeys.TOP_N]);
                        Assert.Equal(expected: DomainConstants.LEADERBOARD_WINDOW_HOURS, actual: document.InitialState[GameFrameStateKeys.ROLLING_WINDOW_HOURS]);
                }

                /// <summary>
                /// After 2 minutes without touch the screen starts over for the next visitor.
                /// The timeout is text, because ALKsPersonalUI only takes text props.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_ShellResetsAfterIdleTimeout()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);

                        // Assert
                        UiNode shell = Assert.IsType<UiNode>(@object: document.Shell);

                        Assert.Equal(expected: "KioskShell", actual: shell.Type);
                        Assert.Equal(expected: "120", actual: shell.Props!["IdleTimeoutSeconds"]);
                        Assert.Equal(expected: "resetSession", actual: shell.Events!["idleTimeout"][0].Type);
                }

                /// <summary>
                /// A game type without a view builder fails at once, so a screen never gets a half-built game.
                /// An empty list of view builders tests the rule without inventing a new game type.
                /// </summary>
                [Fact]
                public void BuildDocument_NoViewBuilderForGameType_Throws()
                {
                        // Arrange
                        GameFrameBuilder builderWithoutGames = new(gameViewBuilders: [], imageReferences: new FakeImageReferenceLookup());
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act and Assert
                        Assert.Throws<NotSupportedException>(testCode: () => builderWithoutGames.BuildDocument(game: game, pictureReferences: this._noPictures));
                }

                /// <summary>
                /// Verifies that the Result view renders a Leaderboard configured to highlight the current player
                /// and display an 11th fallback row when ranked outside the Top 10, and that "Spil igen" resets
                /// the session before navigating back to the player name/age view.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_ResultViewShowsHighlightedLeaderboardAndResetsNameOnReplay()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);
                        UiNode resultView = document.Views[GameFrameViews.RESULT];

                        // Assert
                        UiNode leaderboard = Assert.Single(collection: resultView.Children!, predicate: child => child.Type == "Leaderboard");
                        Assert.Equal(expected: "{{playerName}}", actual: leaderboard.Props!["HighlightValue"]);
                        Assert.Equal(expected: GameFrameStateKeys.PLAYER_RANK, actual: leaderboard.Props["FallbackRankStateKey"]);
                        Assert.Equal(expected: GameFrameStateKeys.PLAYER_NAME, actual: leaderboard.Props["FallbackNameStateKey"]);
                        Assert.Equal(expected: GameFrameStateKeys.SCORE, actual: leaderboard.Props["FallbackScoreStateKey"]);
                        Assert.Equal(expected: "...", actual: leaderboard.Props["SeparatorText"]);

                        UiNode playAgainButton = Assert.Single(collection: resultView.Children!, predicate: child => child.Type == "ActionButton");
                        IReadOnlyList<UiAction> actions = playAgainButton.Events!["click"];
                        Assert.Equal(expected: 2, actual: actions.Count);
                        Assert.Equal(expected: "resetSession", actual: actions[0].Type);
                        Assert.Equal(expected: "navigate", actual: actions[1].Type);
                        Assert.Equal(expected: GameFrameViews.PLAYER, actual: actions[1].Target);
                }
        }
}

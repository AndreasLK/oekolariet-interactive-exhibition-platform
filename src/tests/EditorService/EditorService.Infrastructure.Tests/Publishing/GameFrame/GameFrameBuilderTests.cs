using EditorService.Domain.Common;
using EditorService.Domain.Entities.SortingGames;
using EditorService.Infrastructure.Publishing.GameFrame;
using EditorService.Infrastructure.Publishing.ScreenDocuments;
using EditorService.Infrastructure.Tests.TestData;

namespace EditorService.Infrastructure.Tests.Publishing.GameFrame
{
        /// <summary>
        /// Verifies the stateless 3-view kiosk frame contract: start/post-game highscore board with highlighted
        /// player row and 11th fallback row, single-button player entry (no "Spil uden navn"), automatic return
        /// to the start screen after each round (no "Spil igen"), idle timeout reset, and unsupported-game guard.
        /// </summary>
        public class GameFrameBuilderTests
        {
                // The builder as configured in production, with a fake image lookup to avoid ContentService HTTP calls.
                private readonly GameFrameBuilder _builder = new(gameViewBuilders: [new SortingGameViewBuilder()], imageReferences: new FakeImageReferenceLookup());

                // These tests cover the frame structure rather than image assets, so an empty lookup map suffices.
                private readonly Dictionary<Guid, string> _noPictures = [];

                /// <summary>
                /// Verifies the document contains exactly the three stateless views: highscore, player, and game.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_HasThreeStatelessViews()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);

                        // Assert
                        string[] expectedViews = [GameFrameViews.HIGHSCORE, GameFrameViews.PLAYER, GameFrameViews.GAME];

                        Assert.Equal(expected: expectedViews.Order(), actual: document.Views.Keys.Order());
                }

                /// <summary>
                /// Verifies the kiosk always boots onto the highscore start screen.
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
                /// Verifies initial state carries the leaderboard window/size rules and explicitly initializes
                /// <c>playerRank</c> to null so <c>resetSession</c> clears any previous player highlight.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_StartStateHasFrameRulesAndNullPlayerRank()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);

                        // Assert
                        Assert.Equal(expected: game.Id.ToString(), actual: document.InitialState[GameFrameStateKeys.GAME_ID]);
                        Assert.Equal(expected: DomainConstants.LEADERBOARD_SIZE, actual: document.InitialState[GameFrameStateKeys.TOP_N]);
                        Assert.Equal(expected: DomainConstants.LEADERBOARD_WINDOW_HOURS, actual: document.InitialState[GameFrameStateKeys.ROLLING_WINDOW_HOURS]);
                        Assert.True(condition: document.InitialState.ContainsKey(key: GameFrameStateKeys.PLAYER_RANK));
                        Assert.Null(@object: document.InitialState[GameFrameStateKeys.PLAYER_RANK]);
                }

                /// <summary>
                /// Verifies the kiosk resets after 2 minutes without touch for the next visitor.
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
                /// Verifies an unsupported game type fails immediately instead of publishing a half-built document.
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
		/// Verifies the start/post-game Highscore view configures the Leaderboard to highlight the just-finished
		/// player and append an 11th fallback row when ranked outside Top 10, and resets session state when
		/// "Start spil" is clicked.
		/// </summary>
		[Fact]
                public void BuildDocument_SortingGame_HighscoreViewHighlightsPlayerAndResetsOnStart()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);
                        UiNode highscoreView = document.Views[GameFrameViews.HIGHSCORE];

                        // Assert
                        UiNode leaderboard = Assert.Single(collection: Descendants(node: highscoreView), predicate: child => child.Type == "Leaderboard");
                        Assert.Equal(expected: "{{playerName}}", actual: leaderboard.Props!["HighlightValue"]);
                        Assert.Equal(expected: GameFrameStateKeys.PLAYER_RANK, actual: leaderboard.Props["FallbackRankStateKey"]);
                        Assert.Equal(expected: GameFrameStateKeys.PLAYER_NAME, actual: leaderboard.Props["FallbackNameStateKey"]);
                        Assert.Equal(expected: GameFrameStateKeys.SCORE, actual: leaderboard.Props["FallbackScoreStateKey"]);
                        Assert.Equal(expected: "...", actual: leaderboard.Props["SeparatorText"]);

                        // Only "Start spil" exists (no "Spil igen" button), and it resets session before navigating to player entry.
                        UiNode startButton = Assert.Single(collection: Descendants(node: highscoreView), predicate: child => child.Type == "ActionButton");
                        Assert.Equal(expected: GameFrameTexts.START_GAME, actual: startButton.Props!["Text"]);
                        IReadOnlyList<UiAction> actions = startButton.Events!["click"];
                        Assert.Equal(expected: 2, actual: actions.Count);
                        Assert.Equal(expected: "resetSession", actual: actions[0].Type);
                        Assert.Equal(expected: "navigate", actual: actions[1].Type);
                        Assert.Equal(expected: GameFrameViews.PLAYER, actual: actions[1].Target);
                }

                /// <summary>
                /// Verifies the Highscore view shows Otto Odder via a local static mascot route (not an inline base64
                /// data URI rejected by ContentService) with a speech bubble, and that he is only visible on the start screen.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_HighscoreViewShowsOttoOnStartScreen()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);
                        List<UiNode> nodes = Descendants(node: document.Views[GameFrameViews.HIGHSCORE]).ToList();

                        // Assert
                        UiNode otto = Assert.Single(collection: nodes, predicate: node => node.Type == "Image");
                        Assert.Equal(expected: "/mascot/otto_waving.gif", actual: otto.Props!["Source"]);
                        Assert.DoesNotContain(expectedSubstring: ";base64,", actualString: otto.Props!["Source"], comparisonType: StringComparison.OrdinalIgnoreCase);

                        Assert.Contains(collection: nodes, filter: node => node.Text == GameFrameTexts.OTTO_BEST_AGE_GROUP);
                        Assert.Contains(collection: nodes, filter: node => node.Text == GameFrameTexts.OTTO_GREETING);

                        Assert.Contains(collection: nodes, filter: node =>
                                node.VisibleWhen?.Key == GameFrameStateKeys.PLAYER_RANK && node.VisibleWhen.Operator == "isEmpty");
                }

                /// <summary>
                /// Verifies the Player view has only the single "Start" button (no "Spil uden navn" option).
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_PlayerViewHasNoPlayWithoutNameOption()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);
                        UiNode playerView = document.Views[GameFrameViews.PLAYER];

                        // Assert
                        UiNode startButton = Assert.Single(collection: playerView.Children!, predicate: child => child.Type == "ActionButton");
                        Assert.Equal(expected: GameFrameTexts.START, actual: startButton.Props!["Text"]);

                        // Assert: ScreenKeyboard uses letters-only setup (no numbers/symbols) and clears SubmitText.
                        UiNode keyboard = Assert.Single(collection: playerView.Children!, predicate: child => child.Type == "ScreenKeyboard");
                        Assert.NotNull(@object: keyboard.Props);
                        Assert.Equal(expected: "Nordic", actual: keyboard.Props["Layout"]);
                        Assert.Equal(expected: "lettersonly", actual: keyboard.Props["Setup"]);
                        Assert.Equal(expected: string.Empty, actual: keyboard.Props["SubmitText"]);

                        // Assert: age NumberInput disallows negative and decimal values and enforces 1..120 bounds.
                        UiNode ageInput = Assert.Single(collection: playerView.Children!, predicate: child => child.Type == "NumberInput");
                        Assert.NotNull(@object: ageInput.Props);
                        Assert.Equal(expected: "1", actual: ageInput.Props["Min"]);
                        Assert.Equal(expected: "120", actual: ageInput.Props["Max"]);
                        Assert.Equal(expected: "false", actual: ageInput.Props["AllowNegative"]);
                        Assert.Equal(expected: "false", actual: ageInput.Props["AllowDecimal"]);
                }

                /// <summary>
                /// Verifies completing a game submits the score and navigates directly back to the Highscore start screen.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_OnGameCompletedNavigatesBackToHighscore()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);
                        UiNode gameView = document.Views[GameFrameViews.GAME];
                        UiNode sortingGameNode = Assert.Single(collection: gameView.Children!);
                        IReadOnlyList<UiAction> onCompleted = sortingGameNode.Events!["completed"];

                        // Assert
                        UiAction navigateAction = onCompleted.Last();
                        Assert.Equal(expected: "navigate", actual: navigateAction.Type);
                        Assert.Equal(expected: GameFrameViews.HIGHSCORE, actual: navigateAction.Target);
                }

                /// <summary>
                /// Verifies clicking Start validates the player name via <c>ValidatePlayerName</c> before conditionally
                /// navigating to the game view, and that the player view renders a conditional validation error node.
                /// </summary>
                [Fact]
                public void BuildDocument_SortingGame_StartValidatesPlayerNameBeforeNavigatingToGame()
                {
                        // Arrange
                        SortingGameEntity game = GameFactory.CreateWithOneItem();

                        // Act
                        ScreenDocument document = this._builder.BuildDocument(game: game, pictureReferences: this._noPictures);
                        UiNode playerView = document.Views[GameFrameViews.PLAYER];
                        UiNode startButton = Assert.Single(collection: playerView.Children!, predicate: child => child.Type == "ActionButton");
                        IReadOnlyList<UiAction> onClick = startButton.Events!["click"];

                        // Assert: first action calls ValidatePlayerName with playerName, and navigation is gated on isPlayerNameValid == true.
                        Assert.Equal(expected: "hostCommand", actual: onClick[0].Type);
                        Assert.Equal(expected: "ValidatePlayerName", actual: onClick[0].Target);
                        Assert.Contains(expected: GameFrameStateKeys.PLAYER_NAME, collection: onClick[0].PayloadKeys!);

                        UiAction navigateAction = onClick.Last();
                        Assert.Equal(expected: "navigate", actual: navigateAction.Type);
                        Assert.Equal(expected: GameFrameViews.GAME, actual: navigateAction.Target);
                        Assert.NotNull(@object: navigateAction.When);
                        Assert.Equal(expected: GameFrameStateKeys.IS_PLAYER_NAME_VALID, actual: navigateAction.When.Key);
                        Assert.Equal(expected: "equals", actual: navigateAction.When.Operator);
                        Assert.Equal(expected: true, actual: navigateAction.When.Value);

                        // Assert: player view includes an error text node bound to playerNameError.
                        Assert.Contains(
                                collection: playerView.Children!,
                                filter: child => child.Type == "Text"
                                        && child.VisibleWhen?.Key == GameFrameStateKeys.PLAYER_NAME_ERROR
                                        && child.VisibleWhen.Operator == "isNotEmpty");
                }

                /// <summary>Returns <paramref name="node"/> and every node below it, depth-first.</summary>
                private static IEnumerable<UiNode> Descendants(UiNode node)
                {
                        yield return node;

                        if (node.Children is null)
                        {
                                yield break;
                        }

                        foreach (UiNode child in node.Children)
                        {
                                foreach (UiNode descendant in Descendants(node: child))
                                {
                                        yield return descendant;
                                }
                        }
                }
        }
}

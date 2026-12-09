using EditorService.Application.Interfaces.Publishing;
using EditorService.Domain.Common;
using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
using EditorService.Infrastructure.Publishing.GameFrame.Interfaces;
using EditorService.Infrastructure.Publishing.ScreenDocuments;
using EditorService.Infrastructure.Publishing.ScreenDocuments.Factories;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EditorService.Infrastructure.Publishing.GameFrame
{
        /// <summary>
        /// Builds the document a screen gets when a game is published: the frame (highscore, name and age,
        /// result, "Er det stadig …?") around the game itself. The frame is the same for every game type;
        /// the game view comes from the IGameViewBuilder for the game's type.
        /// </summary>
        public sealed class GameFrameBuilder : IGameSnapshotBuilder
        {
                // The commands ScreenServer handles. The names must match ScreenServer exactly.
                private const string FETCH_LEADERBOARD = "FetchLeaderboard";
                private const string SUBMIT_SCORE = "SubmitScore";
                private const string FETCH_STATS = "FetchStats";
                private const string SET_GUEST_SESSION = "SetGuestSession";
                private readonly IImageReferenceLookup _imageReferences;

                // ALKsPersonalUI reads camelCase and ignores missing fields, so null fields are left out.
                private static readonly JsonSerializerOptions JSON_OPTIONS = new()
                {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                };

                private readonly IReadOnlyList<IGameViewBuilder> _gameViewBuilders;


                /// <summary>
                /// Creates the builder with one game view builder per game type.
                /// </summary>
                /// <param name="gameViewBuilders">All registered game view builders, e.g. SortingGameViewBuilder.</param>
                /// <param name="imageReferences">Finds the reference the screen uses for each image.</param>
                public GameFrameBuilder(IEnumerable<IGameViewBuilder> gameViewBuilders, IImageReferenceLookup imageReferences)
                {
                        this._gameViewBuilders = gameViewBuilders.ToList();
                        this._imageReferences = imageReferences;
                }


                /// <inheritdoc />
                public async Task<string> BuildAsync(GameEntity game, CancellationToken cancellationToken)
                {
                        // The screen needs "picture.{node}.{guid}" for each image, and only ContentService knows the node.
                        IReadOnlyDictionary<Guid, string> pictureReferences = await this._imageReferences.GetPictureReferencesAsync(
                                imageIds: game.GetImageIds(),
                                cancellationToken: cancellationToken);

                        ScreenDocument document = this.BuildDocument(game: game, pictureReferences: pictureReferences);

                        return JsonSerializer.Serialize(value: document, options: JSON_OPTIONS);
                }


                /// <summary>
                /// Builds the document as records. Public so the tests can check it without reading JSON.
                /// </summary>
                /// <exception cref="NotSupportedException">No game view builder exists for the game's type.</exception>
                public ScreenDocument BuildDocument(GameEntity game, IReadOnlyDictionary<Guid, string> pictureReferences)
                {
                        // Only game types with a view builder can be sent, so a screen never gets a half-built game.
                        IGameViewBuilder? gameViewBuilder = this._gameViewBuilders.FirstOrDefault(predicate: builder => builder.GameType == game.Type);

                        if (gameViewBuilder is null)
                        {
                                throw new NotSupportedException(message: $"Snapshots for {game.Type} are not supported yet.");
                        }

                        // The views are added one at a time in the next steps. The game view is ready now.
                        Dictionary<string, UiNode> views = new()
                        {
                                [GameFrameViews.HIGHSCORE] = this.BuildHighscoreView(game: game),
                                [GameFrameViews.PLAYER] = this.BuildPlayerView(),
                                [GameFrameViews.RESULT] = this.BuildResultView(),
                                [GameFrameViews.SAME_PLAYER] = this.BuildSamePlayerView(),
                                [GameFrameViews.GAME] = gameViewBuilder.Build(game: game, onCompleted: this.BuildOnGameCompleted(), pictureReferences: pictureReferences)
                        };

                        return new ScreenDocument
                        {
                                Id = $"game-{game.Id}",
                                Title = game.Title,
                                ThemePreset = "Default",
                                ThemeOverrides = GameFrameTheme.OVERRIDES,
                                InitialState = this.BuildInitialState(game: game),
                                Shell = this.BuildShell(game: game),
                                InitialView = GameFrameViews.HIGHSCORE,
                                Views = views
                        };
                }


                /// <summary>
                /// The values the screen starts with. resetSession brings them back, so a new visitor starts clean.
                /// </summary>
                private Dictionary<string, object?> BuildInitialState(GameEntity game)
                {
                        return new Dictionary<string, object?>
                        {
                                [GameFrameStateKeys.GAME_ID] = game.Id.ToString(),
                                [GameFrameStateKeys.ROLLING_WINDOW_HOURS] = DomainConstants.LEADERBOARD_WINDOW_HOURS,
                                [GameFrameStateKeys.TOP_N] = DomainConstants.LEADERBOARD_SIZE,
                                [GameFrameStateKeys.PLAYER_NAME] = string.Empty,
                                [GameFrameStateKeys.PLAYER_AGE] = null,
                                [GameFrameStateKeys.SCORE] = 0,
                                [GameFrameStateKeys.IS_TIMED_OUT] = false,
                                [GameFrameStateKeys.IS_GUEST_ACTIVE] = false,
                                [GameFrameStateKeys.BEST_AGE_GROUP] = string.Empty,
                                [GameFrameStateKeys.IS_OFFLINE] = false
                        };
                }


                /// <summary>
                /// The frame around every view: KioskShell resets the screen after 2 minutes without touch,
                /// and AspectRatioFrame keeps the game's shape. ViewOutlet is where the active view is drawn.
                /// </summary>
                private UiNode BuildShell(GameEntity game)
                {
                        (int width, int height) = game.ScreenFormat.ToAspectRatio();

                        // resetSession clears the visitor and goes back to the first view (highscore).
                        // The highscore list is then fetched again, so it is fresh for the next visitor.
                        List<UiAction> onIdle =
                        [
                                UiActionFactory.ResetSession(),
                                this.BuildSendGuestSession(),
                                this.BuildFetchLeaderboard(),
                                this.BuildFetchStats()
                        ];

                        return new UiNode
                        {
                                Type = "KioskShell",
                                Props = new Dictionary<string, string>
                                {
                                        ["IdleTimeoutSeconds"] = DomainConstants.IDLE_TIMEOUT_SECONDS.ToString(provider: CultureInfo.InvariantCulture)
                                },
                                Events = new Dictionary<string, IReadOnlyList<UiAction>>
                                {
                                        ["idleTimeout"] = onIdle
                                },
                                Children =
                                [
                                        new UiNode
                                        {
                                                Type = "AspectRatioFrame",
                                                Props = new Dictionary<string, string>
                                                {
                                                        ["AspectWidth"] = width.ToString(provider: CultureInfo.InvariantCulture),
                                                        ["AspectHeight"] = height.ToString(provider: CultureInfo.InvariantCulture)
                                                },
                                                Children = [new UiNode { Type = "ViewOutlet" }]
                                        }
                                ]
                        };
                }

                /// <summary>
                /// View 1: the start. The game's title, the top 10 of the last 3 hours, the best age group and "Start spil",
                /// centered on the screen.
                /// </summary>
                private UiNode BuildHighscoreView(GameEntity game)
                {
                        // Reads the rows ScreenServer puts in DataSources["leaderboard"]: rank, name, age, score.
                        UiNode leaderboard = new()
                        {
                                Type = "Leaderboard",
                                Props = new Dictionary<string, string>
                                {
                                        ["TopCount"] = DomainConstants.LEADERBOARD_SIZE.ToString(provider: CultureInfo.InvariantCulture),
                                        ["Columns"] = "Navn:name,Point:score",
                                        ["RankHeader"] = "#",
                                        ["EmptyText"] = GameFrameTexts.HIGHSCORE_EMPTY
                                },
                                Style = GameFrameStyles.LEADERBOARD
                        };

                        // FetchStats leaves bestAgeGroup empty when offline or without data, so the label hides itself.
                        UiCondition hasBestAgeGroup = new() { Key = GameFrameStateKeys.BEST_AGE_GROUP, Operator = "isNotEmpty" };

                        UiNode startButton = UiNodeFactory.Button(
                                text: GameFrameTexts.START_GAME,
                                onClick: [UiActionFactory.Navigate(view: GameFrameViews.PLAYER)],
                                style: GameFrameStyles.BUTTON);

                        return UiNodeFactory.Column(gap: GameFrameStyles.VIEW_GAP, style: GameFrameStyles.SCREEN, children:
                        [
                                UiNodeFactory.Text(text: game.Title, style: GameFrameStyles.TITLE),
                                UiNodeFactory.Text(text: GameFrameTexts.HIGHSCORE_HEADING, style: GameFrameStyles.BODY),
                                leaderboard,
                                UiNodeFactory.Text(text: GameFrameTexts.BEST_AGE_GROUP, style: GameFrameStyles.BADGE, visibleWhen: hasBestAgeGroup),
                                startButton
                        ]);
                }

                /// <summary>
                /// View 2: the visitor writes a name and an age. The age is required, so both start buttons are disabled until it is set.
                /// "Spil uden navn" clears the name, so the visitor does not come on the highscore list.
                /// </summary>
                private UiNode BuildPlayerView()
                {
                        UiCondition ageMissing = new() { Key = GameFrameStateKeys.PLAYER_AGE, Operator = "isEmpty" };

                        // Nordic has Æ, Ø and Å. The buttons get Danish texts instead of the library's "Clear" and "Done ✓".
                        UiNode nameKeyboard = new()
                        {
                                Type = "ScreenKeyboard",
                                BindKey = GameFrameStateKeys.PLAYER_NAME,
                                Props = new Dictionary<string, string>
                                {
                                        ["Layout"] = "Nordic",
                                        ["Placeholder"] = GameFrameTexts.NAME_PLACEHOLDER,
                                        ["ClearText"] = GameFrameTexts.KEYBOARD_CLEAR,
                                        ["SubmitText"] = GameFrameTexts.KEYBOARD_DONE
                                },
                                Style = GameFrameStyles.KEYBOARD
                        };

                        // NumberInput does not show its label, so the question is a text of its own above it.
                        UiNode ageLabel = UiNodeFactory.Text(text: GameFrameTexts.AGE_LABEL, style: GameFrameStyles.HEADING);

                        UiNode ageInput = new()
                        {
                                Type = "NumberInput",
                                BindKey = GameFrameStateKeys.PLAYER_AGE,
                                Style = GameFrameStyles.NUMBER_INPUT
                        };

                        UiNode startButton = UiNodeFactory.Button(
                                text: GameFrameTexts.START,
                                onClick: this.BuildStartGame(),
                                style: GameFrameStyles.BUTTON,
                                disabledWhen: ageMissing);

                        // The name is cleared first; then the round starts like the normal start button.
                        UiNode withoutNameButton = UiNodeFactory.Button(
                                text: GameFrameTexts.PLAY_WITHOUT_NAME,
                                onClick: [UiActionFactory.SetState(key: GameFrameStateKeys.PLAYER_NAME, value: string.Empty), .. this.BuildStartGame()],
                                variant: "Outline",
                                style: GameFrameStyles.BUTTON,
                                disabledWhen: ageMissing);

                        return UiNodeFactory.Column(gap: GameFrameStyles.VIEW_GAP, style: GameFrameStyles.SCREEN, children:
                        [
                                UiNodeFactory.Text(text: GameFrameTexts.NAME_HEADING, style: GameFrameStyles.HEADING),
                                nameKeyboard,
                                ageLabel,
                                ageInput,
                                UiNodeFactory.Row(gap: GameFrameStyles.BUTTON_ROW_GAP, style: GameFrameStyles.BUTTON_ROW, children: [startButton, withoutNameButton])
                        ]);
                }

                /// <summary>
                /// View 4: the score and the live Top 10 leaderboard with the current player's row highlighted.
                /// </summary>
                /// <remarks>
                /// Uses <c>ALKsPersonalUI</c> 3.4.4's <c>Leaderboard</c> highlight and out-of-top-N fallback props:
                /// when the visitor finished within Top 10, their row is highlighted in-place; when they finished below
                /// Top 10 (e.g. rank 12), the table appends a separator row (<c>...</c>) and an 11th highlighted row with
                /// their actual rank, name, and score from state. Clicking "Spil igen" resets the session and goes straight
                /// to the name/age view so players must type their name fresh instead of replaying under the previous name.
                /// </remarks>
                private UiNode BuildResultView()
                {
                        UiCondition hasName = new() { Key = GameFrameStateKeys.PLAYER_NAME, Operator = "isNotEmpty" };
                        UiCondition noName = new() { Key = GameFrameStateKeys.PLAYER_NAME, Operator = "isEmpty" };

                        // Highlight the visitor's row in the Top 10 list, or render an 11th fallback row when ranked below Top 10.
                        UiNode resultLeaderboard = new()
                        {
                                Type = "Leaderboard",
                                Props = new Dictionary<string, string>
                                {
                                        ["TopCount"] = DomainConstants.LEADERBOARD_SIZE.ToString(provider: CultureInfo.InvariantCulture),
                                        ["Columns"] = "Navn:name,Point:score",
                                        ["RankHeader"] = "#",
                                        ["EmptyText"] = GameFrameTexts.HIGHSCORE_EMPTY,
                                        ["SeparatorText"] = "...",
                                        ["HighlightValue"] = $"{{{{{GameFrameStateKeys.PLAYER_NAME}}}}}",
                                        ["FallbackRankStateKey"] = GameFrameStateKeys.PLAYER_RANK,
                                        ["FallbackNameStateKey"] = GameFrameStateKeys.PLAYER_NAME,
                                        ["FallbackScoreStateKey"] = GameFrameStateKeys.SCORE
                                },
                                Style = GameFrameStyles.LEADERBOARD
                        };

                        // Always reset the session before navigating to the player view so the next round requires typing a name fresh.
                        UiNode playAgainButton = UiNodeFactory.Button(
                                text: GameFrameTexts.PLAY_AGAIN,
                                onClick:
                                [
                                        UiActionFactory.ResetSession(),
                                        UiActionFactory.Navigate(view: GameFrameViews.PLAYER)
                                ],
                                style: GameFrameStyles.BUTTON);

                        return UiNodeFactory.Column(gap: GameFrameStyles.VIEW_GAP, style: GameFrameStyles.SCREEN, children:
                        [
                                UiNodeFactory.Text(text: GameFrameTexts.RESULT_HEADING, style: GameFrameStyles.TITLE, visibleWhen: hasName),
                                UiNodeFactory.Text(text: GameFrameTexts.RESULT_HEADING_NO_NAME, style: GameFrameStyles.TITLE, visibleWhen: noName),
                                UiNodeFactory.Text(text: GameFrameTexts.RESULT_SCORE, style: GameFrameStyles.HEADING),
                                resultLeaderboard,
                                playAgainButton
                        ]);
                }


                /// <summary>
                /// View 5: "Er det stadig {{playerName}}?". Yes starts the game again with the same name and age.
                /// No clears the visitor with resetSession and goes to name and age, so a new child can take over.
                /// </summary>
                private UiNode BuildSamePlayerView()
                {
                        UiNode yesButton = UiNodeFactory.Button(
                                text: GameFrameTexts.SAME_PLAYER_YES,
                                onClick: this.BuildStartGame(),
                                style: GameFrameStyles.BUTTON);

                        UiNode noButton = UiNodeFactory.Button(
                                text: GameFrameTexts.SAME_PLAYER_NO,
                                onClick: [UiActionFactory.ResetSession(), UiActionFactory.Navigate(view: GameFrameViews.PLAYER)],
                                variant: "Outline",
                                style: GameFrameStyles.BUTTON);

                        return UiNodeFactory.Column(gap: GameFrameStyles.VIEW_GAP, style: GameFrameStyles.SCREEN, children:
                        [
                                UiNodeFactory.Text(text: GameFrameTexts.SAME_PLAYER_QUESTION, style: GameFrameStyles.TITLE),
                                UiNodeFactory.Row(gap: GameFrameStyles.BUTTON_ROW_GAP, style: GameFrameStyles.BUTTON_ROW, children: [yesButton, noButton])
                        ]);
                }

                /// <summary>
                /// What happens when the game ends: the score is sent to HighscoreService through ScreenServer,
                /// and the result view shows the score and the place in the top 10.
                /// </summary>
                private List<UiAction> BuildOnGameCompleted()
                {
                        UiAction submitScore = UiActionFactory.HostCommand(command: SUBMIT_SCORE, payloadKeys:
                        [
                                GameFrameStateKeys.GAME_ID,
                                GameFrameStateKeys.PLAYER_NAME,
                                GameFrameStateKeys.PLAYER_AGE,
                                GameFrameStateKeys.SCORE,
                                GameFrameStateKeys.ITEM_THROWS,
                                GameFrameStateKeys.IS_TIMED_OUT,
                                GameFrameStateKeys.ROLLING_WINDOW_HOURS,
                                GameFrameStateKeys.TOP_N
                        ]);

                        return
                        [
                                submitScore,
                                UiActionFactory.SetState(key: GameFrameStateKeys.IS_GUEST_ACTIVE, value: false),
                                this.BuildSendGuestSession(),
                                UiActionFactory.Navigate(view: GameFrameViews.RESULT)
                        ];
                }

                /// <summary>
                /// Starts a round: tells ScreenServer a visitor is playing, so it does not swap the game mid-round, and shows the game.
                /// </summary>
                private List<UiAction> BuildStartGame()
                {
                        return
                        [
                                UiActionFactory.SetState(key: GameFrameStateKeys.IS_GUEST_ACTIVE, value: true),
                                this.BuildSendGuestSession(),
                                UiActionFactory.Navigate(view: GameFrameViews.GAME)
                        ];
                }


                /// <summary>
                /// Sends isGuestActive to ScreenServer. While it is true, ScreenServer waits with new versions of the game.
                /// </summary>
                private UiAction BuildSendGuestSession()
                {
                        return UiActionFactory.HostCommand(command: SET_GUEST_SESSION, payloadKeys: [GameFrameStateKeys.IS_GUEST_ACTIVE]);
                }

                /// <summary>
                /// Asks ScreenServer for the top 10 of the last 3 hours. The answer lands in DataSources["leaderboard"].
                /// </summary>
                private UiAction BuildFetchLeaderboard()
                {
                        return UiActionFactory.HostCommand(
                                command: FETCH_LEADERBOARD,
                                payloadKeys: [GameFrameStateKeys.GAME_ID, GameFrameStateKeys.ROLLING_WINDOW_HOURS, GameFrameStateKeys.TOP_N]);
                }


                /// <summary>
                /// Asks ScreenServer for the best age group over all plays. The answer lands in the state as "bestAgeGroup".
                /// </summary>
                private UiAction BuildFetchStats()
                {
                        return UiActionFactory.HostCommand(command: FETCH_STATS, payloadKeys: [GameFrameStateKeys.GAME_ID]);
                }
        }
}

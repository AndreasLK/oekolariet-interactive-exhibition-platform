using EditorService.Application.Interfaces.Publishing;
using EditorService.Domain.Common;
using EditorService.Domain.Entities;
using EditorService.Domain.Enums;
using EditorService.Infrastructure.Publishing.GameFrame.Interfaces;
using EditorService.Infrastructure.Publishing.GameFrame.Mascot;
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
        /// Builds the stateless screen document published to kiosks: the shared frame (start/post-game highscore board
        /// and player name/age entry) wrapping the game view produced by the matching <see cref="IGameViewBuilder"/>.
        /// </summary>
        public sealed class GameFrameBuilder : IGameSnapshotBuilder
        {
                // The commands ScreenServer handles. These names must match ScreenServer's IKioskCommandHandler.CommandName values exactly.
                private const string FETCH_LEADERBOARD = "FetchLeaderboard";
                private const string VALIDATE_PLAYER_NAME = "ValidatePlayerName";
                private const string SUBMIT_SCORE = "SubmitScore";
                private const string FETCH_STATS = "FetchStats";
                private const string SET_GUEST_SESSION = "SetGuestSession";

                // ALKsPersonalUI reads camelCase and ignores missing fields, so null fields are omitted to keep payloads compact.
                private static readonly JsonSerializerOptions JSON_OPTIONS = new()
                {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                };

                private readonly IImageReferenceLookup _imageReferences;
                private readonly IReadOnlyList<IGameViewBuilder> _gameViewBuilders;

                /// <summary>
                /// Initializes a new instance of the <see cref="GameFrameBuilder"/> class.
                /// </summary>
                /// <param name="gameViewBuilders">All registered game view builders, e.g. <see cref="SortingGameViewBuilder"/>.</param>
                /// <param name="imageReferences">Resolves managed ContentService picture references for images used in the game.</param>
                public GameFrameBuilder(IEnumerable<IGameViewBuilder> gameViewBuilders, IImageReferenceLookup imageReferences)
                {
                        this._gameViewBuilders = gameViewBuilders.ToList();
                        this._imageReferences = imageReferences;
                }

                /// <inheritdoc />
                public async Task<string> BuildAsync(GameEntity game, CancellationToken cancellationToken)
                {
                        // The screen needs "picture.{node}.{guid}" for each image, and only ContentService knows the owning storage node.
                        IReadOnlyDictionary<Guid, string> pictureReferences = await this._imageReferences.GetPictureReferencesAsync(
                                imageIds: game.GetImageIds(),
                                cancellationToken: cancellationToken);

                        ScreenDocument document = this.BuildDocument(game: game, pictureReferences: pictureReferences);

                        return JsonSerializer.Serialize(value: document, options: JSON_OPTIONS);
                }

                /// <summary>
                /// Builds the screen document as strongly typed records. Public so unit tests can inspect it without parsing JSON.
                /// </summary>
                /// <param name="game">The game entity to package.</param>
                /// <param name="pictureReferences">Resolved ContentService picture references keyed by image ID.</param>
                /// <returns>The complete <see cref="ScreenDocument"/> containing the three kiosk views.</returns>
                /// <exception cref="NotSupportedException">Thrown when no <see cref="IGameViewBuilder"/> exists for <paramref name="game"/>'s type.</exception>
                public ScreenDocument BuildDocument(GameEntity game, IReadOnlyDictionary<Guid, string> pictureReferences)
                {
                        // Only game types with a view builder can be published so a kiosk never receives a half-built experience.
                        IGameViewBuilder? gameViewBuilder = this._gameViewBuilders.FirstOrDefault(predicate: builder => builder.GameType == game.Type);

                        if (gameViewBuilder is null)
                        {
                                throw new NotSupportedException(message: $"Snapshots for {game.Type} are not supported yet.");
                        }

                        // Stateless 3-view kiosk loop: Highscore (start & post-game) -> Player entry -> Game -> back to Highscore.
                        Dictionary<string, UiNode> views = new()
                        {
                                [GameFrameViews.HIGHSCORE] = this.BuildHighscoreView(game: game),
                                [GameFrameViews.PLAYER] = this.BuildPlayerView(),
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
                /// Builds the initial kiosk state dictionary. <c>resetSession</c> restores these exact defaults so every
                /// new visitor starts cleanly with no leftover player name, rank, or score highlight.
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
                                [GameFrameStateKeys.PLAYER_RANK] = null,
                                [GameFrameStateKeys.SCORE] = 0,
                                [GameFrameStateKeys.IS_TIMED_OUT] = false,
                                [GameFrameStateKeys.IS_GUEST_ACTIVE] = false,
                                [GameFrameStateKeys.BEST_AGE_GROUP] = string.Empty,
                                [GameFrameStateKeys.IS_OFFLINE] = false,
                                [GameFrameStateKeys.IS_PLAYER_NAME_VALID] = false,
                                [GameFrameStateKeys.PLAYER_NAME_ERROR] = string.Empty
                        };
                }

                /// <summary>
                /// Builds the outer shell around every view: <c>KioskShell</c> resets the session after 2 minutes without touch,
                /// and <c>AspectRatioFrame</c> preserves the game's configured screen format around <c>ViewOutlet</c>.
                /// </summary>
                private UiNode BuildShell(GameEntity game)
                {
                        (int width, int height) = game.ScreenFormat.ToAspectRatio();

                        // On idle timeout, resetSession clears any prior player highlight and returns to the start screen,
                        // then refreshes the leaderboard and age-group statistics for the next visitor.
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
		/// View 1 (start and post-game screen): displays the game title, Top 10 leaderboard of the last 3 hours,
		/// and "Start spil" on the left, with Otto Odder and his speech bubble on the right.
		/// </summary>
		/// <remarks>
		/// Immediately after a round finishes, the kiosk navigates back here while <c>playerName</c>, <c>playerRank</c>,
		/// and <c>score</c> are still in state: <c>ALKsPersonalUI</c>'s <c>Leaderboard</c> highlights the just-finished
		/// player's row in green (<see cref="GameFrameTheme.BUTTON"/> via <c>AccentColor</c>), or appends a separator
		/// (<c>...</c>) and an 11th highlighted row with their actual rank (<c>#123</c>), name, and score when ranked
		/// outside the Top 10. Clicking "Start spil" runs <c>resetSession</c> first so the next visitor starts stateless.
		/// Otto's speech bubble shares the best age group when stats exist (see <see cref="BuildOttoMascot"/>).
		/// </remarks>
                private UiNode BuildHighscoreView(GameEntity game)
                {
                        // When idle or on first load, playerName is empty and playerRank is null, so no row is highlighted and no 11th row is shown.
                        // Right after a game ends, SubmitScore populates playerRank and DataSources["leaderboard"], highlighting the player who just played.
                        UiNode leaderboard = new()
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

                        // Reset session before entering player setup so any previous player's name, age, score, and rank are wiped clean.
                        UiNode startButton = UiNodeFactory.Button(
                                text: GameFrameTexts.START_GAME,
                                onClick:
                                [
                                        UiActionFactory.ResetSession(),
                                        UiActionFactory.Navigate(view: GameFrameViews.PLAYER)
                                ],
                                style: GameFrameStyles.BUTTON);

                        UiNode highscoreContent = UiNodeFactory.Column(gap: GameFrameStyles.VIEW_GAP, style: GameFrameStyles.HIGHSCORE_CONTENT, children:
                        [
                                UiNodeFactory.Text(text: game.Title, style: GameFrameStyles.TITLE),
                                UiNodeFactory.Text(text: GameFrameTexts.HIGHSCORE_HEADING, style: GameFrameStyles.BODY),
                                leaderboard,
                                startButton
                        ]);

                        // Otto sits to the right of the leaderboard; Row wraps him below it on narrow (portrait) screens.
                        return UiNodeFactory.Row(gap: GameFrameStyles.MASCOT_GAP, style: GameFrameStyles.SCREEN, children:
                        [
                                highscoreContent,
                                this.BuildOttoMascot()
                        ]);
                }

                /// <summary>
		/// Otto Odder on the right side of the start screen: a speech bubble above the waving mascot.
		/// The bubble shares the best age group when stats exist, otherwise it shows a general greeting.
		/// Otto is hidden on the post-game screen (when <c>playerRank</c> is set).
		/// </summary>
		private UiNode BuildOttoMascot()
                {
                        UiCondition hasBestAgeGroup = new() { Key = GameFrameStateKeys.BEST_AGE_GROUP, Operator = "isNotEmpty" };
                        UiCondition noBestAgeGroup = new() { Key = GameFrameStateKeys.BEST_AGE_GROUP, Operator = "isEmpty" };

                        UiNode speechBubble = new()
                        {
                                Type = "Box",
                                Style = GameFrameStyles.SPEECH_BUBBLE,
                                Children =
                                [
                                        UiNodeFactory.Text(text: GameFrameTexts.OTTO_BEST_AGE_GROUP, style: GameFrameStyles.SPEECH_TEXT, visibleWhen: hasBestAgeGroup),
                                        UiNodeFactory.Text(text: GameFrameTexts.OTTO_GREETING, style: GameFrameStyles.SPEECH_TEXT, visibleWhen: noBestAgeGroup)
                                ]
                        };

                        UiNode otto = new()
                        {
                                Type = "Image",
                                Props = new Dictionary<string, string>
                                {
                                        ["Source"] = OttoMascotImages.Waving,
                                        ["Alt"] = GameFrameTexts.OTTO_ALT
                                },
                                Style = GameFrameStyles.OTTO_IMAGE
                        };

                        // Waving Otto belongs to the start screen only: right after a round, playerRank is set and he steps aside.
                        // The end screen gets its own happy/sad Otto later.
                        UiCondition isStartScreen = new() { Key = GameFrameStateKeys.PLAYER_RANK, Operator = "isEmpty" };

                        UiNode mascot = UiNodeFactory.Column(gap: GameFrameStyles.VIEW_GAP, style: GameFrameStyles.MASCOT, children: [speechBubble, otto]);

                        return mascot with { VisibleWhen = isStartScreen };
                }

                /// <summary>
                /// View 2: the visitor enters their name and age. Age is required before "Start" is enabled.
                /// </summary>
                private UiNode BuildPlayerView()
                {
                        UiCondition ageMissing = new() { Key = GameFrameStateKeys.PLAYER_AGE, Operator = "isEmpty" };
                        UiCondition hasNameError = new() { Key = GameFrameStateKeys.PLAYER_NAME_ERROR, Operator = "isNotEmpty" };

                        // Nordic letters-only layout keeps Æ, Ø, and Å while hiding the number row and special symbols.
                        // SubmitText is cleared because visitors advance via the Start button after entering age.
                        UiNode nameKeyboard = new()
                        {
                                Type = "ScreenKeyboard",
                                BindKey = GameFrameStateKeys.PLAYER_NAME,
                                Props = new Dictionary<string, string>
                                {
                                        ["Layout"] = "Nordic",
                                        ["Setup"] = "lettersonly",
                                        ["Placeholder"] = GameFrameTexts.NAME_PLACEHOLDER,
                                        ["ClearText"] = GameFrameTexts.KEYBOARD_CLEAR,
                                        ["SubmitText"] = string.Empty
                                },
                                Style = GameFrameStyles.KEYBOARD
                        };

                        // Displays the Danish validation message returned by ValidatePlayerName when the name is not approved.
                        UiNode nameError = UiNodeFactory.Text(
                                text: $"{{{{{GameFrameStateKeys.PLAYER_NAME_ERROR}}}}}",
                                style: GameFrameStyles.ERROR,
                                visibleWhen: hasNameError);

                        // NumberInput does not render its own label, so the prompt is placed directly above it.
                        UiNode ageLabel = UiNodeFactory.Text(text: GameFrameTexts.AGE_LABEL, style: GameFrameStyles.HEADING);

                        UiNode ageInput = new()
                        {
                                Type = "NumberInput",
                                BindKey = GameFrameStateKeys.PLAYER_AGE,
                                Props = new Dictionary<string, string>
                                {
                                        ["Min"] = DomainConstants.MIN_PLAYER_AGE.ToString(provider: CultureInfo.InvariantCulture),
                                        ["Max"] = DomainConstants.MAX_PLAYER_AGE.ToString(provider: CultureInfo.InvariantCulture),
                                        ["AllowNegative"] = "false",
                                        ["AllowDecimal"] = "false"
                                },
                                Style = GameFrameStyles.NUMBER_INPUT
                        };

                        UiNode startButton = UiNodeFactory.Button(
                                text: GameFrameTexts.START,
                                onClick: this.BuildStartGame(),
                                style: GameFrameStyles.START_BUTTON,
                                disabledWhen: ageMissing);

                        return UiNodeFactory.Column(gap: GameFrameStyles.VIEW_GAP, style: GameFrameStyles.SCREEN, children:
                        [
                                UiNodeFactory.Text(text: GameFrameTexts.NAME_HEADING, style: GameFrameStyles.HEADING),
                                nameKeyboard,
                                nameError,
                                ageLabel,
                                ageInput,
                                startButton
                        ]);
                }

                /// <summary>
                /// Builds the action sequence executed when a round finishes: submits the score to HighscoreService
                /// through ScreenServer, marks the guest session inactive, refreshes age-group stats, and returns
                /// straight to the start screen (<see cref="GameFrameViews.HIGHSCORE"/>) with the player highlighted.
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
                                this.BuildFetchStats(),
                                UiActionFactory.Navigate(view: GameFrameViews.HIGHSCORE)
                        ];
                }

                /// <summary>
                /// Starts a round: validates the player name against ScreenServer's approved-names list, and only activates
                /// the guest session and navigates to the game view when <c>isPlayerNameValid</c> is true.
                /// </summary>
                private List<UiAction> BuildStartGame()
                {
                        UiCondition isPlayerNameValid = new()
                        {
                                Key = GameFrameStateKeys.IS_PLAYER_NAME_VALID,
                                Operator = "equals",
                                Value = true
                        };

                        return
                        [
                                UiActionFactory.HostCommand(command: VALIDATE_PLAYER_NAME, payloadKeys: [GameFrameStateKeys.PLAYER_NAME]),
                                UiActionFactory.SetState(key: GameFrameStateKeys.IS_GUEST_ACTIVE, value: true, when: isPlayerNameValid),
                                this.BuildSendGuestSession(when: isPlayerNameValid),
                                UiActionFactory.Navigate(view: GameFrameViews.GAME, when: isPlayerNameValid)
                        ];
                }

                /// <summary>
                /// Sends <c>isGuestActive</c> to ScreenServer so pending UI updates wait until the active round ends.
                /// </summary>
                private UiAction BuildSendGuestSession(UiCondition? when = null)
                {
                        return UiActionFactory.HostCommand(
                                command: SET_GUEST_SESSION,
                                payloadKeys: [GameFrameStateKeys.IS_GUEST_ACTIVE],
                                when: when);
                }

                /// <summary>
                /// Requests the Top 10 leaderboard of the last 3 hours from ScreenServer into <c>DataSources["leaderboard"]</c>.
                /// </summary>
                private UiAction BuildFetchLeaderboard()
                {
                        return UiActionFactory.HostCommand(
                                command: FETCH_LEADERBOARD,
                                payloadKeys: [GameFrameStateKeys.GAME_ID, GameFrameStateKeys.ROLLING_WINDOW_HOURS, GameFrameStateKeys.TOP_N]);
                }

                /// <summary>
                /// Requests the best-performing age group from ScreenServer into state key <c>bestAgeGroup</c>.
                /// </summary>
                private UiAction BuildFetchStats()
                {
                        return UiActionFactory.HostCommand(command: FETCH_STATS, payloadKeys: [GameFrameStateKeys.GAME_ID]);
                }
        }
}

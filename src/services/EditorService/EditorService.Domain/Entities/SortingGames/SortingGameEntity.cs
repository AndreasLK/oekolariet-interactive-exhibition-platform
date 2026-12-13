using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;
using EditorService.Domain.Common;
using EditorService.Domain.ValueObjects;

namespace EditorService.Domain.Entities.SortingGames
{
        /// <summary>
        /// A drag-and-drop game where the player sorts items into category receivers.
        /// Aggregate root: category receivers and category items are only added and changed through this class.
        /// </summary>
        public sealed class SortingGameEntity : GameEntity
        {
                // The category receivers and category items belong to this game. Only the game itself can add or remove them.
                private readonly List<CategoryReceiverEntity> _categoryReceivers = [];
                private readonly List<CategoryItemEntity> _categoryItems = [];

                /// <summary>
                /// Initializes a new instance of the <see cref="SortingGameEntity"/> class for EF Core.
                /// Use <see cref="Create"/> to make a new sorting game.
                /// </summary>
                private SortingGameEntity()
                {
                }

                /// <summary>Gets the kind of game, which is always a sorting game.</summary>
                public override GameType Type => GameType.SortingGame;

                /// <summary>Gets the category receivers in the game. Read-only from the outside.</summary>
                public IReadOnlyList<CategoryReceiverEntity> CategoryReceivers => this._categoryReceivers;

                /// <summary>Gets the category items in the game. Read-only from the outside.</summary>
                public IReadOnlyList<CategoryItemEntity> CategoryItems => this._categoryItems;

                /// <summary>Gets how long one round of the game lasts, in seconds.</summary>
                public int DurationSeconds { get; private set; }
                /// <summary>
                /// Creates a new sorting game as a draft.
                /// </summary>
                /// <param name="title">The title of the game.</param>
                /// <param name="actorId">The identifier of the actor creating the game.</param>
                /// <param name="now">The current UTC time.</param>
                /// <returns>A new <see cref="SortingGameEntity"/>.</returns>
                public static SortingGameEntity Create(string title, string actorId, DateTimeOffset now)
                {
                        SortingGameEntity game = new();
                        game.InitializeGame(title: title, actorId: actorId, now: now);
                        // A new game starts with the default duration. The employee can change it in the editor.
                        game.DurationSeconds = DomainConstants.DEFAULT_GAME_DURATION_SECONDS;
                        return game;
                }

                /// <summary>
                /// Checks that the sorting game is complete before it can be published.
                /// </summary>
                protected override void EnsureReadyToPublish()
                {
                        // A sorting game needs at least one category receiver and one category item before it can be shown on a screen.
                        if (this._categoryReceivers.Count == 0)
                        {
                                throw new DomainValidationException(message: "A sorting game must have at least one category receiver before it can be published.");
                        }

                        if (this._categoryItems.Count == 0)
                        {
                                throw new DomainValidationException(message: "A sorting game must have at least one category item before it can be published.");
                        }
                }

                /// <summary>
                /// Gets the images on the category receivers and category items.
                /// Receivers and items without an image are skipped, and an image used more than once is only listed once.
                /// </summary>
                /// <returns>Each image identifier once.</returns>
                public override IReadOnlyList<Guid> GetImageIds()
                {
                        // A HashSet only keeps each value once, so the same image on two items is not sent twice.
                        HashSet<Guid> imageIds = [];

                        // Include the optional game background image so ContentService bundles it and ScreenServer caches it locally.
                        if (this.BackgroundImageId is Guid backgroundImageId)
                        {
                                imageIds.Add(item: backgroundImageId);
                        }

                        foreach (CategoryReceiverEntity receiver in this._categoryReceivers)
                        {
                                if (receiver.ImageId is Guid imageId)
                                {
                                        imageIds.Add(item: imageId);
                                }
                        }

                        foreach (CategoryItemEntity item in this._categoryItems)
                        {
                                if (item.ImageId is Guid imageId)
                                {
                                        imageIds.Add(item: imageId);
                                }
                        }

                        return imageIds.ToList();
                }

                /// <summary>
                /// The highest score a player can get: every item that appears during the round, sorted right.
                /// No new items appear in the last <see cref="DomainConstants.NO_SPAWN_SECONDS_AT_END"/> seconds,
                /// so the last item can still be sorted. The screen uses the same rule.
                /// </summary>
                /// <returns>The maximum score in points.</returns>
                public int CalculateMaxScore()
                {
                        // 1. Items only appear until a few seconds before the end.
                        int spawnWindowSeconds = this.DurationSeconds - DomainConstants.NO_SPAWN_SECONDS_AT_END;

                        // 2. Count every item that appears. An item appears after each interval, as long as it is inside the window.
                        //    Integer division rounds down, so an interval that does not fit one more time is not counted.
                        int itemCount = 0;
                        foreach (CategoryItemEntity item in this._categoryItems)
                        {
                                int timesItAppears = spawnWindowSeconds / item.SpawnRate.IntervalSeconds;
                                itemCount += timesItAppears * item.SpawnRate.Count;
                        }

                        // 3. Every item sorted right gives points.
                        return itemCount * DomainConstants.POINTS_PER_CORRECT_ITEM;
                }

                /// <summary>
                /// Judges how hard the game is, from how the visitors did compared to the max score.
                /// </summary>
                /// <param name="averageScore">The visitors' average score. May be below zero.</param>
                /// <param name="maxScorePercent">How many percent of the plays reached the max score.</param>
                /// <param name="playCount">How many times the game has been played.</param>
                /// <returns>The difficulty, or <see cref="Difficulty.NotEnoughData"/> if it cannot be judged yet.</returns>
                public Difficulty RateDifficulty(double averageScore, double maxScorePercent, int playCount)
                {
                        // 1. Too few plays, or a game without items, cannot be judged.
                        int maxScore = this.CalculateMaxScore();
                        if (playCount < DomainConstants.MIN_PLAYS_FOR_DIFFICULTY || maxScore <= 0)
                        {
                                return Difficulty.NotEnoughData;
                        }

                        // 2. Many players reach the max score: too easy, whatever the average says.
                        if (maxScorePercent > DomainConstants.TOO_EASY_MAX_SCORE_ABOVE_PERCENT)
                        {
                                return Difficulty.TooEasy;
                        }

                        // 3. The average is far below the max score: too hard. Otherwise: fitting.
                        double averagePercent = averageScore / maxScore * 100;
                        if (averagePercent < DomainConstants.TOO_HARD_BELOW_PERCENT)
                        {
                                return Difficulty.TooHard;
                        }
                        else
                        {
                                return Difficulty.Fitting;
                        }
                }

                /// <summary>
                /// Adds a new category receiver, e.g. a bin, to the game.
                /// </summary>
                /// <param name="name">The name of the category receiver.</param>
                /// <param name="color">The color of the category receiver, or <see langword="null"/>.</param>
                /// <param name="imageId">The identifier of the image in Content Service, or <see langword="null"/>.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <returns>The new <see cref="CategoryReceiverEntity"/>.</returns>
                public CategoryReceiverEntity AddCategoryReceiver(string name, string? color, Guid? imageId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Create the category receiver. It checks its own values.
                        CategoryReceiverEntity categoryReceiver = CategoryReceiverEntity.Create(name: name, color: color, imageId: imageId);

                        // 3. Add it to the game and mark the game as changed.
                        this._categoryReceivers.Add(item: categoryReceiver);
                        this.MarkEdited(actorId: actorId, now: now);

                        return categoryReceiver;
                }

                /// <summary>
                /// Adds a new category item, e.g. a piece of waste, to the game.
                /// </summary>
                /// <param name="name">The name of the category item.</param>
                /// <param name="explanation">The explanation shown to the player, or <see langword="null"/>.</param>
                /// <param name="imageId">The identifier of the image in Content Service, or <see langword="null"/>.</param>
                /// <param name="categoryReceiverId">The identifier of the correct category receiver in this game.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <returns>The new <see cref="CategoryItemEntity"/>.</returns>
                /// <exception cref="DomainValidationException">Thrown when the category receiver does not exist in this game.</exception>
                public CategoryItemEntity AddCategoryItem(string name, string? explanation, Guid? imageId, Guid categoryReceiverId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. The item must point to a category receiver that exists in this game.
                        bool receiverExists = this._categoryReceivers.Any(predicate: receiver => receiver.Id == categoryReceiverId);
                        if (!receiverExists)
                        {
                                throw new DomainValidationException(message: "The category receiver does not exist in this game.");
                        }

                        // 3. Create the category item. It checks its own values.
                        CategoryItemEntity categoryItem = CategoryItemEntity.Create(name: name, explanation: explanation, imageId: imageId, categoryReceiverId: categoryReceiverId);

                        // 4. Add it to the game and mark the game as changed.
                        this._categoryItems.Add(item: categoryItem);
                        this.MarkEdited(actorId: actorId, now: now);

                        return categoryItem;
                }
                /// <summary>
                /// Removes a category receiver and all category items that belong to it.
                /// </summary>
                /// <param name="categoryReceiverId">The identifier of the category receiver to remove.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="DomainValidationException">Thrown when the category receiver does not exist in this game.</exception>
                public void RemoveCategoryReceiver(Guid categoryReceiverId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);
                        // 2. Find the category receiver in the game.
                        CategoryReceiverEntity? categoryReceiver = this._categoryReceivers.FirstOrDefault(predicate: receiver => receiver.Id == categoryReceiverId);
                        if (categoryReceiver is null)
                        {
                                throw new DomainValidationException(message: "The category receiver does not exist in this game.");
                        }
                        // 3. Remove all items that belong to this category receiver.
                        this._categoryItems.RemoveAll(match: item => item.CategoryReceiverId == categoryReceiverId);
                        // 4. Remove the category receiver itself and mark the game as changed.
                        this._categoryReceivers.Remove(item: categoryReceiver);
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Removes a category item from the game.    
                /// </summary>
                /// <param name="categoryItemId">The identifier of the category item to remove.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="DomainValidationException">Thrown when the category item does not exist in this game.</exception>
                public void RemoveCategoryItem(Guid categoryItemId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);
                        // 2. Find the category item in the game.
                        CategoryItemEntity? categoryItem = this._categoryItems.FirstOrDefault(predicate: item => item.Id == categoryItemId);
                        if (categoryItem is null)
                        {
                                throw new DomainValidationException(message: "The category item does not exist in this game.");
                        }
                        // 3. Remove the category item and mark the game as changed.
                        this._categoryItems.Remove(item: categoryItem);
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Updates a Category Reciever
                /// </summary>
                /// <param name="categoryReceiverId"></param>
                /// <param name="name"></param>
                /// <param name="color"></param>
                /// <param name="imageId"></param>
                /// <param name="lockToken"></param>
                /// <param name="actorId"></param>
                /// <param name="now"></param>
                /// <exception cref="DomainValidationException"></exception>
                public void UpdateCategoryReceiver(Guid categoryReceiverId, string name, string? color, Guid? imageId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);
                        // 2. Find the category receiver in the game.
                        CategoryReceiverEntity? categoryReceiver = this._categoryReceivers.FirstOrDefault(predicate: receiver => receiver.Id == categoryReceiverId);
                        if (categoryReceiver is null)
                        {
                                throw new DomainValidationException(message: "The category receiver does not exist in this game.");
                        }
                        // 3. Update the category receiver and mark the game as changed.
                        categoryReceiver.UpdateName(name: name);
                        categoryReceiver.UpdateAppearance(color: color, imageId: imageId);
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Changes the name, explanation and image of a category item.
                /// The item stays in its category: an employee cannot move an item to another category.
                /// </summary>
                /// <param name="categoryItemId">The identifier of the item to change.</param>
                /// <param name="name">The new name of the item.</param>
                /// <param name="explanation">The explanation shown to the player, or <see langword="null"/>.</param>
                /// <param name="imageId">The identifier of the image in Content Service, or <see langword="null"/>.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="DomainValidationException">Thrown when the item does not exist in this game, or a value is not valid.</exception>
                public void UpdateCategoryItem(Guid categoryItemId, string name, string? explanation, Guid? imageId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Find the category item in the game.
                        CategoryItemEntity? categoryItem = this._categoryItems.FirstOrDefault(predicate: item => item.Id == categoryItemId);
                        if (categoryItem is null)
                        {
                                throw new DomainValidationException(message: "The category item does not exist in this game.");
                        }

                        // 3. Update the category item and mark the game as changed.
                        categoryItem.UpdateName(name: name);
                        categoryItem.UpdateExplanation(explanation: explanation);
                        categoryItem.UpdateImage(imageId: imageId);
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Changes how long one round of the game lasts.
                /// </summary>
                /// <param name="durationSeconds">The new duration in seconds, from 30 to 600.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="DomainValidationException">Thrown when the duration is not allowed.</exception>
                public void ChangeDuration(int durationSeconds, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Check the duration.
                        bool isAllowedDuration = durationSeconds >= DomainConstants.MIN_GAME_DURATION_SECONDS
                                && durationSeconds <= DomainConstants.MAX_GAME_DURATION_SECONDS;

                        if (!isAllowedDuration)
                        {
                                throw new DomainValidationException(message: $"Game duration must be between {DomainConstants.MIN_GAME_DURATION_SECONDS} and {DomainConstants.MAX_GAME_DURATION_SECONDS} seconds.");
                        }

                        // 3. Change it and mark the game as changed.
                        this.DurationSeconds = durationSeconds;
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Moves a category receiver to a new place on the screen.
                /// </summary>
                /// <param name="categoryReceiverId">The identifier of the category receiver to move.</param>
                /// <param name="position">The new position of the middle of the category receiver.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                public void MoveCategoryReceiver(Guid categoryReceiverId, Position position, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Find the category receiver and move it.
                        CategoryReceiverEntity categoryReceiver = this.FindCategoryReceiver(categoryReceiverId: categoryReceiverId);
                        categoryReceiver.MoveTo(position: position);

                        // 3. Mark the game as changed.
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Changes the size of a category receiver.
                /// </summary>
                /// <param name="categoryReceiverId">The identifier of the category receiver to resize.</param>
                /// <param name="scale">The new size.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                public void ResizeCategoryReceiver(Guid categoryReceiverId, Scale scale, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Find the category receiver and resize it.
                        CategoryReceiverEntity categoryReceiver = this.FindCategoryReceiver(categoryReceiverId: categoryReceiverId);
                        categoryReceiver.Resize(scale: scale);

                        // 3. Mark the game as changed.
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Changes the size of a category item.
                /// </summary>
                /// <param name="categoryItemId">The identifier of the category item to resize.</param>
                /// <param name="scale">The new size.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                public void ResizeCategoryItem(Guid categoryItemId, Scale scale, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Find the category item and resize it.
                        CategoryItemEntity categoryItem = this.FindCategoryItem(categoryItemId: categoryItemId);
                        categoryItem.Resize(scale: scale);

                        // 3. Mark the game as changed.
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Changes the area on the screen where a category item appears.
                /// </summary>
                /// <param name="categoryItemId">The identifier of the category item.</param>
                /// <param name="spawnArea">The new area.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                public void ChangeCategoryItemSpawnArea(Guid categoryItemId, Area spawnArea, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Find the category item and change its area.
                        CategoryItemEntity categoryItem = this.FindCategoryItem(categoryItemId: categoryItemId);
                        categoryItem.ChangeSpawnArea(spawnArea: spawnArea);

                        // 3. Mark the game as changed.
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Changes how often a category item appears.
                /// </summary>
                /// <param name="categoryItemId">The identifier of the category item.</param>
                /// <param name="spawnRate">The new spawn rate.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                public void ChangeCategoryItemSpawnRate(Guid categoryItemId, SpawnRate spawnRate, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        // 1. Only the person holding the lock may change the game.
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // 2. Find the category item and change how often it appears.
                        CategoryItemEntity categoryItem = this.FindCategoryItem(categoryItemId: categoryItemId);
                        categoryItem.ChangeSpawnRate(spawnRate: spawnRate);

                        // 3. Mark the game as changed.
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Finds a category receiver in this game.
                /// </summary>
                /// <param name="categoryReceiverId">The identifier of the category receiver.</param>
                /// <returns>The category receiver.</returns>
                /// <exception cref="DomainValidationException">Thrown when the category receiver does not exist in this game.</exception>
                private CategoryReceiverEntity FindCategoryReceiver(Guid categoryReceiverId)
                {
                        CategoryReceiverEntity? categoryReceiver = this._categoryReceivers.FirstOrDefault(predicate: receiver => receiver.Id == categoryReceiverId);
                        if (categoryReceiver is null)
                        {
                                throw new DomainValidationException(message: "The category receiver does not exist in this game.");
                        }

                        return categoryReceiver;
                }

                /// <summary>
                /// Finds a category item in this game.
                /// </summary>
                /// <param name="categoryItemId">The identifier of the category item.</param>
                /// <returns>The category item.</returns>
                /// <exception cref="DomainValidationException">Thrown when the category item does not exist in this game.</exception>
                private CategoryItemEntity FindCategoryItem(Guid categoryItemId)
                {
                        CategoryItemEntity? categoryItem = this._categoryItems.FirstOrDefault(predicate: item => item.Id == categoryItemId);
                        if (categoryItem is null)
                        {
                                throw new DomainValidationException(message: "The category item does not exist in this game.");
                        }

                        return categoryItem;
                }
        }
}

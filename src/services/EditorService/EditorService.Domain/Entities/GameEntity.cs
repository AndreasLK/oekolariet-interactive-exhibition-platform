using System;
using System.Collections.Generic;
using System.Security.AccessControl;
using System.Text;
using EditorService.Domain.Common;
using EditorService.Domain.Enums;
using EditorService.Domain.Exceptions;


namespace EditorService.Domain.Entities
{
        /// <summary>
        /// Base class and aggregate root for every game built in the editor.
        /// Holds what all games share: title, status, template, theme and the edit lock.
        /// Concrete games (<c>SortingGameEntity</c>, <c>QuizEntity</c>) inherit from this class.
        /// </summary>
        public abstract class GameEntity : BaseEntity
        {
                /// <summary>
                /// Initializes a new instance of the <see cref="GameEntity"/> class for ORM materialization.
                /// </summary>
                protected GameEntity()
                {
                }
                public abstract GameType Type { get; }
                public string Title { get; private set; } = string.Empty;
                public GameStatus Status { get; private set; }
                public Guid? TemplateId { get; private set; }

                /// <summary>Gets the shape of the screen the game is made for. New games are 16:9.</summary>
                public ScreenFormat ScreenFormat { get; private set; } = ScreenFormat.Landscape16x9;

                /// <summary>Gets the optional ContentService image ID used as the game's background image.</summary>
                public Guid? BackgroundImageId { get; private set; }
                public DateTimeOffset? PublishedAt { get; private set; }
                public EditLockEntity? EditLock { get; private set; }

                // The screens the game has been sent to. Changed only through RecordScreenPublication.
                private readonly List<ScreenPublicationEntity> _screenPublications = [];

                /// <summary>Gets the screens the game has been sent to, and what happened on each.</summary>
                public IReadOnlyList<ScreenPublicationEntity> ScreenPublications => this._screenPublications;

                /// <summary>
                /// Determines whether the game is currently locked for editing by another user.
                /// </summary>
                /// <param name="now"></param>
                /// <returns></returns>
                public bool IsLocked(DateTimeOffset now)
                {
                        return this.EditLock is not null && this.EditLock.IsActive(now: now);
                }

                /// <summary>
                /// Takes the edit lock. If the same person on the same device already holds it, the lock is renewed.
                /// </summary>
                /// <param name="holderName">The name of the person editing.</param>
                /// <param name="deviceName">The device the person is editing from.</param>
                /// <param name="now">The current UTC time.</param>
                /// <returns>The lock token the editor session must send with every change.</returns>
                /// <exception cref="GameLockedException">Thrown when someone else holds an active lock.</exception>
                public Guid AcquireLock(string holderName, string deviceName, DateTimeOffset now)
                {
                        // 1. No lock, or the lock has expired: create a new lock.
                        if (this.EditLock is null || !this.EditLock.IsActive(now: now))
                        {
                                this.EditLock = EditLockEntity.Create(holderName: holderName, deviceName: deviceName, now: now);
                                this.RenewConcurrencyStamp();
                                return this.EditLock.LockToken;
                        }

                        // 2. Someone else holds the lock: stop with an error that says who.
                        if (!this.EditLock.IsHeldBy(holderName: holderName, deviceName: deviceName))
                        {
                                throw new GameLockedException(
                                        message: $"Game is locked by {this.EditLock.HolderName} on {this.EditLock.DeviceName} since {this.EditLock.LockedAt:u}.");
                        }

                        // 3. The caller already holds the lock: renew it and return the same token.
                        this.EditLock.Renew(now: now);
                        this.RenewConcurrencyStamp();
                        return this.EditLock.LockToken;

                }

                /// <summary>
                /// Extends the edit lock. The editor calls this regularly while the game is open.
                /// </summary>
                /// <param name="lockToken">The token returned by <see cref="AcquireLock"/>.</param>
                /// <param name="now">The current UTC time.</param>
                public void RenewLock(Guid lockToken, DateTimeOffset now)
                {
                        EditLockEntity editLock = this.EnsureLockHeld(lockToken: lockToken, now: now);
                        editLock.Renew(now: now);
                }

                /// <summary>
                /// Releases the edit lock. Does nothing if the token does not match the current lock.
                /// </summary>
                /// <param name="lockToken">The token returned by <see cref="AcquireLock"/>.</param>
                public void ReleaseLock(Guid lockToken)
                {
                        if (this.EditLock is null || this.EditLock.LockToken != lockToken)
                        {
                                return;
                        }

                        this.EditLock = null;
                        this.RenewConcurrencyStamp();
                }

                /// <summary>
                /// Changes the title of the game.
                /// </summary>
                /// <param name="title">The new title.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                public void Rename(string title, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        this.EnsureLockHeld(lockToken: lockToken, now: now);
                        this.Title = ValidateTitle(title: title);
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Chooses the template the game is laid out in.
                /// </summary>
                /// <param name="templateId">The identifier of the template in Content Service.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                public void ChangeTemplate(Guid templateId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        this.EnsureLockHeld(lockToken: lockToken, now: now);
                        this.TemplateId = ValidateReference(id: templateId, fieldName: "Template ID");
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Chooses the shape of the screen the game is made for, e.g. a standing 9:16 screen.
                /// Positions stay the same, because they are in percent; the employee may move things afterwards.
                /// </summary>
                /// <param name="screenFormat">The new shape.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="DomainValidationException">Thrown when the value is not a known format.</exception>
                public void ChangeScreenFormat(ScreenFormat screenFormat, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // An enum can hold any number, e.g. (ScreenFormat)99 from a bad request. Only the four shapes are allowed.
                        if (!Enum.IsDefined(value: screenFormat))
                        {
                                throw new DomainValidationException(message: "The screen format is not known.");
                        }

                        this.ScreenFormat = screenFormat;
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Sets or clears the optional background image displayed behind the game playfield.
                /// </summary>
                /// <param name="backgroundImageId">ContentService image ID, or <c>null</c> to remove the background image.</param>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="DomainValidationException">Thrown when <paramref name="backgroundImageId"/> is <see cref="Guid.Empty"/>.</exception>
                public void ChangeBackgroundImage(Guid? backgroundImageId, Guid lockToken, string actorId, DateTimeOffset now)
                {
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        if (backgroundImageId.HasValue)
                        {
                                ValidateReference(id: backgroundImageId.Value, fieldName: "Background image ID");
                        }

                        this.BackgroundImageId = backgroundImageId;
                        this.MarkEdited(actorId: actorId, now: now);
                }

                /// <summary>
                /// Marks the game as published after checking that it is complete (F10).
                /// Sending it to the screens is done by the application layer.
                /// </summary>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="actorId">The identifier of the actor publishing.</param>
                /// <param name="now">The current UTC time.</param>
                public void Publish(Guid lockToken, string actorId, DateTimeOffset now)
                {
                        this.EnsureLockHeld(lockToken: lockToken, now: now);

                        // The template is optional: the game's own content decides what the screen shows.
                        this.EnsureReadyToPublish();

                        this.Status = GameStatus.Published;
                        this.PublishedAt = now;
                        this.MarkModified(actorId: actorId, now: now);
                }

                /// <summary>
                /// Records what happened when the published game was sent to one screen.
                /// Sending is not an edit, so the game stays published.
                /// </summary>
                /// <param name="screenId">The screen the game was sent to.</param>
                /// <param name="outcome">What happened on the screen.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="DomainValidationException">Thrown when the game is not published.</exception>
                public void RecordScreenPublication(Guid screenId, ScreenPublishOutcome outcome, DateTimeOffset now)
                {
                        // Only a published game can be on a screen. PublishedAt is the version that was sent.
                        if (this.Status != GameStatus.Published || this.PublishedAt is not DateTimeOffset gameVersion)
                        {
                                throw new DomainValidationException(message: "Only a published game can be sent to a screen.");
                        }

                        ScreenPublicationEntity? existing = this._screenPublications.FirstOrDefault(predicate: publication => publication.ScreenId == screenId);

                        if (existing is null)
                        {
                                ScreenPublicationEntity publication = ScreenPublicationEntity.Create(screenId: screenId, outcome: outcome, gameVersion: gameVersion, now: now);
                                this._screenPublications.Add(item: publication);
                        }
                        else
                        {
                                existing.Update(outcome: outcome, gameVersion: gameVersion, now: now);
                        }

                        // Not MarkEdited: that would turn the game back into a draft. Only a new stamp, so parallel saves are caught.
                        this.RenewConcurrencyStamp();
                }

                /// <summary>
                /// Checks that the game may be deleted. Deleting it from the database is done by the application layer.
                /// </summary>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="now">The current UTC time.</param>
                /// <exception cref="EditLockRequiredException">Thrown when the caller does not hold a valid lock.</exception>
                public void EnsureCanBeDeleted(Guid lockToken, DateTimeOffset now)
                {
                        this.EnsureLockHeld(lockToken: lockToken, now: now);
                }

                /// <summary>
                /// Sets up the shared state of a new game. Called from the <c>Create</c> method of each concrete game.
                /// </summary>
                /// <param name="title">The display title of the game.</param>
                /// <param name="actorId">The identifier of the actor creating the game.</param>
                /// <param name="now">The current UTC time.</param>
                protected void InitializeGame(string title, string actorId, DateTimeOffset now)
                {
                        this.Title = ValidateTitle(title: title);
                        this.Status = GameStatus.Draft;
                        this.InitializeAudit(actorId: actorId, now: now);
                }

                /// <summary>
                /// Throws if the caller does not hold an active lock with the given token.
                /// Every method that changes the game, including those in concrete games, must call this first.
                /// </summary>
                /// <param name="lockToken">The token of the lock held by the caller.</param>
                /// <param name="now">The current UTC time.</param>
                /// <returns>The active lock.</returns>
                /// <exception cref="EditLockRequiredException">Thrown when the caller does not hold a valid lock.</exception>
                protected EditLockEntity EnsureLockHeld(Guid lockToken, DateTimeOffset now)
                {
                        if (this.EditLock is null || !this.EditLock.IsActive(now: now))
                        {
                                throw new EditLockRequiredException(message: "The game must be locked before it can be changed.");
                        }

                        if (this.EditLock.LockToken != lockToken)
                        {
                                throw new EditLockRequiredException(message: "The edit lock belongs to another editor session.");
                        }

                        return this.EditLock;
                }

                /// <summary>
                /// Records that the game has changed since it was last published.
                /// </summary>
                /// <param name="actorId">The identifier of the actor making the change.</param>
                /// <param name="now">The current UTC time.</param>
                protected void MarkEdited(string actorId, DateTimeOffset now)
                {
                        this.Status = GameStatus.Draft;
                        this.MarkModified(actorId: actorId, now: now);
                }

                /// <summary>
                /// Checks the rules that are specific to the concrete game before it can be published,
                /// for example that a quiz has questions. Throws <see cref="DomainValidationException"/> if not.
                /// </summary>
                protected abstract void EnsureReadyToPublish();

                /// <summary>
                /// Gets the ContentService images the game uses. A screen may only fetch these images when it shows the game.
                /// </summary>
                /// <returns>Each image identifier once.</returns>
                public abstract IReadOnlyList<Guid> GetImageIds();

                private static string ValidateTitle(string title)
                {
                        if (string.IsNullOrWhiteSpace(value: title))
                        {
                                throw new DomainValidationException(message: "Game title cannot be null or whitespace.");
                        }

                        string trimmed = title.Trim();
                        if (trimmed.Length > DomainConstants.MAX_GAME_TITLE_LENGTH)
                        {
                                throw new DomainValidationException(
                                        message: $"Game title cannot exceed {DomainConstants.MAX_GAME_TITLE_LENGTH} characters.");
                        }

                        return trimmed;
                }

                private static Guid ValidateReference(Guid id, string fieldName)
                {
                        if (id == Guid.Empty)
                        {
                                throw new DomainValidationException(message: $"{fieldName} cannot be empty.");
                        }

                        return id;
                }
        }
}

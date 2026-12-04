using EditorService.Domain.Entities.SortingGames;
using System;

namespace EditorService.Application.Tests.TestData
{
        /// <summary>
        /// Builds sorting games in the states the handler tests need.
        /// It only uses the domain's own methods, so every game it makes follows the domain rules.
        /// </summary>
        public static class GameFactory
        {
                // A fixed point in time, so the tests give the same result every time they run.
                public static readonly DateTimeOffset NOW = new(year: 2026, month: 12, day: 4, hour: 10, minute: 0, second: 0, offset: TimeSpan.Zero);

                public const string ACTOR = "test-user";

                /// <summary>
                /// A new sorting game as it looks right after it was created: a draft without a lock.
                /// </summary>
                /// <returns>A draft game.</returns>
                public static SortingGameEntity CreateDraft()
                {
                        return SortingGameEntity.Create(title: "Affaldsspil", actorId: ACTOR, now: NOW);
                }

                /// <summary>
                /// A draft game that an employee is editing, so the handler can be given a valid lock token.
                /// </summary>
                /// <returns>The game and the lock token.</returns>
                public static GameWithLock CreateLocked()
                {
                        SortingGameEntity game = CreateDraft();
                        Guid lockToken = game.AcquireLock(holderName: "Lise", deviceName: "PC1", now: NOW);
                        return new GameWithLock(Game: game, LockToken: lockToken);
                }

                /// <summary>
                /// A locked game with everything publishing needs: a template, one receiver and one item.
                /// </summary>
                /// <returns>The game and the lock token.</returns>
                public static GameWithLock CreateReadyToPublish()
                {
                        GameWithLock locked = CreateLocked();
                        SortingGameEntity game = locked.Game;
                        Guid lockToken = locked.LockToken;

                        game.ChangeTemplate(templateId: Guid.NewGuid(), lockToken: lockToken, actorId: ACTOR, now: NOW);

                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(
                                name: "Madaffald", color: null, imageId: null, lockToken: lockToken, actorId: ACTOR, now: NOW);

                        game.AddCategoryItem(
                                name: "Bananskræl", explanation: null, imageId: null, categoryReceiverId: receiver.Id,
                                lockToken: lockToken, actorId: ACTOR, now: NOW);

                        return locked;
                }
        }
}

using EditorService.Domain.Entities.SortingGames;

namespace EditorService.Infrastructure.Tests.TestData
{
        public static class GameFactory
        {
                // A fixed point in time, so the tests give the same result every time they run.
                public static readonly DateTimeOffset NOW = new(year: 2026, month: 12, day: 7, hour: 10, minute: 0, second: 0, offset: TimeSpan.Zero);

                public const string ACTOR = "test-user";

                // The item's image, so the tests can check that its picture reference reaches the screen.
                public static readonly Guid ITEM_IMAGE_ID = new(g: "11111111-2222-3333-4444-555555555555");

                public static SortingGameEntity CreateWithOneItem()
                {
                        SortingGameEntity game = SortingGameEntity.Create(title: "Affaldsspil", actorId: ACTOR, now: NOW);
                        Guid lockToken = game.AcquireLock(holderName: ACTOR, deviceName: "PC1", now: NOW);

                        CategoryReceiverEntity receiver = game.AddCategoryReceiver(
                                name: "Madaffald", color: "#2a7", imageId: null, lockToken: lockToken, actorId: ACTOR, now: NOW);

                        game.AddCategoryItem(
                                name: "Bananskræl", explanation: "Det kan komposteres.", imageId: ITEM_IMAGE_ID, categoryReceiverId: receiver.Id,
                                lockToken: lockToken, actorId: ACTOR, now: NOW);

                        return game;
                }
        }
}

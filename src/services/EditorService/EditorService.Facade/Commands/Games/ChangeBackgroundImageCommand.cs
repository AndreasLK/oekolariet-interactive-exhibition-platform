namespace EditorService.Facade.Commands.Games
{
        /// <summary>
        /// Request to set or clear the optional background image of a game.
        /// </summary>
        /// <param name="GameId">The game to update.</param>
        /// <param name="LockToken">The active edit lock token held by the caller.</param>
        /// <param name="BackgroundImageId">ContentService image ID, or <c>null</c> to remove the background image.</param>
        /// <param name="ActorId">The identifier of the actor making the change.</param>
        public sealed record ChangeBackgroundImageCommand(Guid GameId, Guid LockToken, Guid? BackgroundImageId, string ActorId);
}

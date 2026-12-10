namespace EditorService.Sdk.Games.Requests
{
        /// <summary>
        /// Sets or clears the optional background image of a game.
        /// Sent to <c>PUT /api/v1/games/{gameId}/background-image</c>.
        /// </summary>
        /// <param name="BackgroundImageId">ContentService image ID, or <c>null</c> to remove the background image.</param>
        public sealed record ChangeBackgroundImageRequest(Guid? BackgroundImageId);
}

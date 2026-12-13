using EditorService.Sdk.Games.Responses;
using EditorService.Sdk.SortingGames.Responses.CategoryItems;
using EditorService.Sdk.SortingGames.Responses.CategoryRecievers;

namespace EditorService.Sdk.SortingGames.Responses
{
        /// <summary>
        /// A sorting game with everything the editor needs to show it.
        /// </summary>
        /// <param name="Id">The id of the game.</param>
        /// <param name="Title">The title of the game.</param>
        /// <param name="Status">Draft or Published.</param>
        /// <param name="TemplateId">The chosen template, or null.</param>
        /// <param name="ScreenFormat">The shape of the screen the game is made for, e.g. "Landscape16x9".</param>
        /// <param name="PublishedAt">When the game was last published (the newest version), or null if never.</param>
        /// <param name="ScreenPublications">The screens the game has been sent to, with the version each one got.</param>
        /// <param name="CategoryReceivers">All categories in the game.</param>
        /// <param name="CategoryItems">All items in the game. Each item points to its category with CategoryReceiverId.</param>
        /// <param name="DurationSeconds">How long one round of the game lasts, in seconds.</param>
        /// <param name="MaxScore">The highest score a player can get: every item that appears, sorted right.</param>
        /// <param name="BackgroundImageId">Optional ContentService image ID used as the game's background image.</param>
        public sealed record SortingGameDetailsResponse(
                Guid Id,
                string Title,
                string Status,
                Guid? TemplateId,
                string ScreenFormat,
                DateTimeOffset? PublishedAt,
                IReadOnlyList<ScreenPublicationResponse> ScreenPublications,
                int DurationSeconds,
                int MaxScore,
                IReadOnlyList<CategoryReceiverResponse> CategoryReceivers,
                IReadOnlyList<CategoryItemResponse> CategoryItems,
                Guid? BackgroundImageId = null);
}

using EditorService.Facade.DTOs.Games;
using EditorService.Facade.DTOs.SortingGames.CategoryItems;
using EditorService.Facade.DTOs.SortingGames.CategoryRecievers;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.DTOs.SortingGames
{
        /// <summary>
        /// A sorting game with everything the editor needs to show it.
        /// </summary>
        public sealed record SortingGameDetailsDto
        {
                /// <summary>The id of the game.</summary>
                public required Guid Id { get; init; }

                /// <summary>The title of the game.</summary>
                public required string Title { get; init; }

                /// <summary>Draft or Published.</summary>
                public required string Status { get; init; }

                /// <summary>The chosen template in Content Service, or null.</summary>
                public Guid? TemplateId { get; init; }

                /// <summary>The shape of the screen the game is made for, e.g. "Landscape16x9".</summary>
                public required string ScreenFormat { get; init; }

                /// <summary>The optional ContentService image ID used as the game's background image.</summary>
                public Guid? BackgroundImageId { get; init; }

                /// <summary>When the game was last published (the newest version), or null if never.</summary>
                public DateTimeOffset? PublishedAt { get; init; }

                /// <summary>The screens the game has been sent to, with the version each one got.</summary>
                public required IReadOnlyList<ScreenPublicationDto> ScreenPublications { get; init; }

                /// <summary>All categories in the game.</summary>
                public required IReadOnlyList<CategoryReceiverDto> CategoryReceivers { get; init; }

                /// <summary>All items in the game. Each item points to its category with CategoryReceiverId.</summary>
                public required IReadOnlyList<CategoryItemDto> CategoryItems { get; init; }

                /// <summary>How long one round of the game lasts, in seconds.</summary>
                public required int DurationSeconds { get; init; }

                /// <summary>The highest score a player can get, from the domain's rule.</summary>
                public required int MaxScore { get; init; }
        }
}

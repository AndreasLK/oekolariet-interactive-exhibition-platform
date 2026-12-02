using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Facade.DTOs.SortingGames.CategoryItems
{
        /// <summary>
        /// An item the visitor sorts into a category, e.g. "Mælkekarton".
        /// </summary>
        public sealed record CategoryItemDto
        {
                /// <summary>The id of the item.</summary>
                public required Guid Id { get; init; }

                /// <summary>The name of the item.</summary>
                public required string Name { get; init; }

                /// <summary>The explanation shown after the item is sorted.</summary>
                public required string? Explanation { get; init; }

                /// <summary>The image of the item in Content Service.</summary>
                public required Guid? ImageId { get; init; }

                /// <summary>The category the item belongs to.</summary>
                public required Guid CategoryReceiverId { get; init; }

                /// <summary>The size of the item in percent of the normal size.</summary>
                public required int ScalePercent { get; init; }

                /// <summary>The left edge of the area where the item appears, in percent.</summary>
                public required double SpawnAreaX { get; init; }

                /// <summary>The top edge of the area where the item appears, in percent.</summary>
                public required double SpawnAreaY { get; init; }

                /// <summary>The width of the area where the item appears, in percent.</summary>
                public required double SpawnAreaWidth { get; init; }

                /// <summary>The height of the area where the item appears, in percent.</summary>
                public required double SpawnAreaHeight { get; init; }

                /// <summary>How many times the item appears in each interval.</summary>
                public required int SpawnCount { get; init; }

                /// <summary>The length of the interval in seconds.</summary>
                public required int SpawnIntervalSeconds { get; init; }
        }
}

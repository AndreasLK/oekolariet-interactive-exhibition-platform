using System;

namespace EditorService.Facade.DTOs.Statistics
{
        /// <summary>
        /// How often one item was sorted right and wrong. Used to find the items the visitors find hardest.
        /// </summary>
        public sealed record ItemStatisticsDto
        {
                /// <summary>Gets the item.</summary>
                public required Guid ItemId { get; init; }

                /// <summary>
                /// Gets the item's name, e.g. "Bananskræl". HighscoreService only knows the id, so the editor fills it in.
                /// Null when the item has been removed from the game since.
                /// </summary>
                public string? Name { get; init; }

                /// <summary>Gets how many times it was sorted right.</summary>
                public required int CorrectTotal { get; init; }

                /// <summary>Gets how many times it was sorted wrong.</summary>
                public required int WrongTotal { get; init; }

                /// <summary>Gets how many percent of the throws were wrong: Wrong / (Correct + Wrong).</summary>
                public required double WrongPercent { get; init; }
        }
}

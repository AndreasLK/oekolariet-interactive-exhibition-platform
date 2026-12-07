using System.Collections.Generic;

namespace EditorService.Infrastructure.Publishing.ScreenDocuments.SortingGames
{
        /// <summary>
        /// The sorting game's bins and items, sent in the SortingGame node's "data".
        /// ALKsPersonalUI reads "targets" and "items" from it.
        /// </summary>
        public sealed record SortingGameData
        {
                /// <summary>Gets the bins the items are sorted into.</summary>
                public required IReadOnlyList<SortingGameTarget> Targets { get; init; }

                /// <summary>Gets the items the visitor sorts.</summary>
                public required IReadOnlyList<SortingGameItem> Items { get; init; }
        }
}

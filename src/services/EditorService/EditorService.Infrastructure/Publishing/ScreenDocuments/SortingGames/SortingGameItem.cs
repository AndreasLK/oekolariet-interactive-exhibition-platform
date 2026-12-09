namespace EditorService.Infrastructure.Publishing.ScreenDocuments.SortingGames
{
        /// <summary>
        /// One kind of item the visitor sorts. Matches ALKsPersonalUI's SortingItemDefinition.
        /// The spawn area and scale are in percent of the stage.
        /// </summary>
        public sealed record SortingGameItem
        {
                public required string Id { get; init; }

                public required string Name { get; init; }

                /// <summary>Gets the text shown after a wrong answer. Null for none.</summary>
                public string? Explanation { get; init; }

                /// <summary>Gets the image reference the screen's ImageResolver turns into an address. Null for no image.</summary>
                public string? Image { get; init; }

                /// <summary>Gets the id of the bin the item belongs in.</summary>
                public required string TargetId { get; init; }

                public required double ScalePercent { get; init; }

                public required double SpawnXPercent { get; init; }

                public required double SpawnYPercent { get; init; }

                public required double SpawnWidthPercent { get; init; }

                public required double SpawnHeightPercent { get; init; }

                /// <summary>Gets how many appear at a time.</summary>
                public required int SpawnCount { get; init; }

                /// <summary>Gets the seconds between each time they appear.</summary>
                public required double SpawnIntervalSeconds { get; init; }
        }
}

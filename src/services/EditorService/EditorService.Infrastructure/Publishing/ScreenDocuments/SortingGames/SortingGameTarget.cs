namespace EditorService.Infrastructure.Publishing.ScreenDocuments.SortingGames
{
        /// <summary>
        /// One bin on the stage. Matches ALKsPersonalUI's SortingTarget.
        /// Position and scale are in percent, so the game fits any screen size.
        /// </summary>
        public sealed record SortingGameTarget
        {
                public required string Id { get; init; }

                public required string Name { get; init; }

                /// <summary>Gets the bin's color, e.g. "#2a7". Null for the default color.</summary>
                public string? Color { get; init; }

                /// <summary>Gets the image reference the screen's ImageResolver turns into an address. Null for no image.</summary>
                public string? Image { get; init; }

                public required double XPercent { get; init; }

                public required double YPercent { get; init; }

                public required double ScalePercent { get; init; }
        }
}

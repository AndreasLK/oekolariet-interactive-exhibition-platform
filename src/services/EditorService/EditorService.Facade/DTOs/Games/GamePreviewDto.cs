namespace EditorService.Facade.DTOs.Games
{
        /// <summary>
        /// The screen document for the preview. It is the same JSON a screen gets when the game is published.
        /// </summary>
        public sealed record GamePreviewDto
        {
                /// <summary>Gets the screen document as JSON, ready for ALKsPersonalUI's JsonUiRenderer.</summary>
                public required string DocumentJson { get; init; }
        }
}

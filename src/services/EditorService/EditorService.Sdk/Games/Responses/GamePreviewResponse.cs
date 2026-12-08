namespace EditorService.Sdk.Games.Responses
{
        /// <summary>
        /// The screen document for the editor's preview: the same JSON a screen gets when the game is published.
        /// </summary>
        public sealed record GamePreviewResponse
        {
                /// <summary>Gets the screen document as JSON, ready for ALKsPersonalUI's JsonUiRenderer.</summary>
                public required string DocumentJson { get; init; }
        }
}

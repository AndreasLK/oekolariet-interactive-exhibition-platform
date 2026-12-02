namespace EditorService.Presentation.Components.Editor.Stage
{
        /// <summary>Where the stage is on the screen, in pixels. Comes from stage.js.</summary>
        /// <param name="Left">The left edge.</param>
        /// <param name="Top">The top edge.</param>
        /// <param name="Width">The width.</param>
        /// <param name="Height">The height.</param>
        public sealed record StageRect(double Left, double Top, double Width, double Height);
}

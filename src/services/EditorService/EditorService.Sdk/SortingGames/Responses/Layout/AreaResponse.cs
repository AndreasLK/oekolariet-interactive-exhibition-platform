using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Responses.Layout
{
        /// <summary>A rectangle on the game screen in percent.</summary>
        /// <param name="X">The left edge in percent.</param>
        /// <param name="Y">The top edge in percent.</param>
        /// <param name="Width">The width in percent.</param>
        /// <param name="Height">The height in percent.</param>
        public sealed record AreaResponse(double X, double Y, double Width, double Height);
}

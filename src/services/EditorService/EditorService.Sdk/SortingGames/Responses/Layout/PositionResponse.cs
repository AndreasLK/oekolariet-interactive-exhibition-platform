using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Responses.Layout
{
        /// <summary>A point on the game screen in percent.</summary>
        /// <param name="X">The horizontal position in percent.</param>
        /// <param name="Y">The vertical position in percent.</param>
        public sealed record PositionResponse(double X, double Y);
}

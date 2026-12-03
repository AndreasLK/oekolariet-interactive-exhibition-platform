using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Requests.CategoryItems
{
        /// <summary>
        /// The body sent by the editor when the area where an item appears is moved or resized.
        /// </summary>
        /// <param name="X">The left edge in percent (0-100).</param>
        /// <param name="Y">The top edge in percent (0-100).</param>
        /// <param name="Width">The width in percent. X + Width cannot be more than 100.</param>
        /// <param name="Height">The height in percent. Y + Height cannot be more than 100.</param>
        public sealed record ChangeSpawnAreaRequest(double X, double Y, double Width, double Height);
}

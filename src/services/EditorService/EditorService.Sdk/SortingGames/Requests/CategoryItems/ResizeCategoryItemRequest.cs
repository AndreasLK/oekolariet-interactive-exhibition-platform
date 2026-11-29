using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Requests.CategoryItems
{
        /// <summary>
        /// The body sent by the editor when an item is made larger or smaller.
        /// </summary>
        /// <param name="ScalePercent">The new size in percent of the normal size (60-150).</param>
        public sealed record ResizeCategoryItemRequest(int ScalePercent);
}

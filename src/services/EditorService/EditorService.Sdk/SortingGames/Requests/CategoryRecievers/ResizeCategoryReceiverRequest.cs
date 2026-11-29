using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Requests.CategoryRecievers
{
        /// <summary>
        /// The body sent by the editor when a category is made larger or smaller.
        /// </summary>
        /// <param name="ScalePercent">The new size in percent of the normal size (60-150).</param>
        public sealed record ResizeCategoryReceiverRequest(int ScalePercent);
}

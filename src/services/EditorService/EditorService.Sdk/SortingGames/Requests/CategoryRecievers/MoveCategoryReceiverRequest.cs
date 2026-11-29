using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Requests.CategoryRecievers
{
        /// <summary>
        /// The body sent by the editor when a category is dragged to a new place.
        /// </summary>
        /// <param name="X">The new horizontal position of the middle of the category, in percent (0-100).</param>
        /// <param name="Y">The new vertical position of the middle of the category, in percent (0-100).</param>
        public sealed record MoveCategoryReceiverRequest(double X, double Y);
}

using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Requests
{
        /// <summary>
        /// The body sent by the editor when the game duration is changed.
        /// </summary>
        /// <param name="DurationSeconds">How long one round of the game lasts, in seconds (30-600).</param>
        public sealed record ChangeDurationRequest(int DurationSeconds);
}

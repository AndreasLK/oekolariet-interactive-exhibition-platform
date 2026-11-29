using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Requests.CategoryItems
{
        /// <summary>
        /// The body sent by the editor when it changes how often an item appears, e.g. 3 times every 10 seconds.
        /// </summary>
        /// <param name="Count">How many times the item appears in each interval (1-20).</param>
        /// <param name="IntervalSeconds">The length of the interval in seconds (1-120).</param>
        public sealed record ChangeSpawnRateRequest(int Count, int IntervalSeconds);
}

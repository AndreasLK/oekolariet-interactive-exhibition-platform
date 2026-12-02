using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Responses.Layout
{
        /// <summary>How often an item appears.</summary>
        /// <param name="Count">How many times the item appears in each interval.</param>
        /// <param name="IntervalSeconds">The length of the interval in seconds.</param>
        public sealed record SpawnRateResponse(int Count, int IntervalSeconds);
}

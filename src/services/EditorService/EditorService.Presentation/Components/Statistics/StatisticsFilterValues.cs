using System;

namespace EditorService.Presentation.Components.Statistics
{
        /// <summary>
        /// The filters on the statistics page: which period and which ages. Null means "no limit".
        /// </summary>
        /// <param name="FromUtc">Only plays from this time.</param>
        /// <param name="ToUtc">Only plays up to this time.</param>
        /// <param name="MinAge">Only players this age or older.</param>
        /// <param name="MaxAge">Only players this age or younger.</param>
        public sealed record StatisticsFilterValues(DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, int? MinAge, int? MaxAge);
}

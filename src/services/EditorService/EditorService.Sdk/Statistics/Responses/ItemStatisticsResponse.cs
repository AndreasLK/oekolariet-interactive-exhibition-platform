using System;

namespace EditorService.Sdk.Statistics.Responses
{
        /// <summary>
        /// How often one item was sorted right and wrong.
        /// </summary>
        /// <param name="ItemId">The item.</param>
        /// <param name="Name">The item's name, or null if it has been removed from the game since.</param>
        /// <param name="CorrectTotal">How many times it was sorted right.</param>
        /// <param name="WrongTotal">How many times it was sorted wrong.</param>
        /// <param name="WrongPercent">How many percent of the throws were wrong.</param>
        public sealed record ItemStatisticsResponse(Guid ItemId, string? Name, int CorrectTotal, int WrongTotal, double WrongPercent);
}

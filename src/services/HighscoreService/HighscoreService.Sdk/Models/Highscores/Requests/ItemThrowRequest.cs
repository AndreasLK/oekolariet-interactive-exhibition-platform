namespace HighscoreService.Sdk.Models.Highscores.Requests
{
        /// <summary>
        /// Per-item throw count payload sent when recording a play.
        /// </summary>
        /// <param name="ItemId">Identifier of the waste/category item.</param>
        /// <param name="Correct">Number of correct throws for this item (throw count, not points).</param>
        /// <param name="Wrong">Number of wrong throws for this item (throw count, not points).</param>
        public sealed record ItemThrowRequest(
                Guid ItemId,
                int Correct,
                int Wrong);
}


namespace HighscoreService.Sdk.Models.Highscores.Responses
{
        /// <summary>
        /// Per-item throw count returned with a recorded highscore entry.
        /// </summary>
        /// <param name="ItemId">Identifier of the waste/category item.</param>
        /// <param name="Correct">Number of correct throws for this item.</param>
        /// <param name="Wrong">Number of wrong throws for this item.</param>
        public sealed record ItemThrowResponse(
                Guid ItemId,
                int Correct,
                int Wrong);
}


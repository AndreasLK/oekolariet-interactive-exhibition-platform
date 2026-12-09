namespace HighscoreService.Facade.Dtos
{
        /// <summary>
        /// Facade DTO representing throw counts for a single waste/category item in a play.
        /// </summary>
        /// <param name="ItemId">Identifier of the waste/category item.</param>
        /// <param name="Correct">Number of correct throws for this item (throw count, not points).</param>
        /// <param name="Wrong">Number of wrong throws for this item (throw count, not points).</param>
        public sealed record ItemThrowDto(
                Guid ItemId,
                int Correct,
                int Wrong);
}


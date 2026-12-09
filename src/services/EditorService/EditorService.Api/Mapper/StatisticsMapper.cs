using EditorService.Facade.DTOs.Statistics;
using EditorService.Sdk.Statistics.Responses;

namespace EditorService.Api.Mapper
{
        /// <summary>
        /// Translates statistics between the Facade (inside) and the Sdk (outside).
        /// </summary>
        public static class StatisticsMapper
        {
                /// <summary>Turns a game's statistics from the application layer into a response for the editor.</summary>
                /// <param name="dto">The statistics from the application layer.</param>
                /// <returns>The response.</returns>
                public static GameStatisticsResponse ToResponse(GameStatisticsDto dto)
                {
                        PlayStatisticsResponse plays = new(
                                TotalPlays: dto.Plays.TotalPlays,
                                AverageScore: dto.Plays.AverageScore,
                                MaxScoreCount: dto.Plays.MaxScoreCount,
                                MaxScorePercent: dto.Plays.MaxScorePercent,
                                Top10Count: dto.Plays.Top10Count,
                                Top10Percent: dto.Plays.Top10Percent,
                                FirstPlaceCount: dto.Plays.FirstPlaceCount,
                                FirstPlacePercent: dto.Plays.FirstPlacePercent,
                                ScoreDistribution: dto.Plays.ScoreDistribution.Select(selector: ToResponse).ToList(),
                                Items: dto.Plays.Items.Select(selector: ToResponse).ToList(),
                                AgeGroups: dto.Plays.AgeGroups.Select(selector: ToResponse).ToList());

                        return new GameStatisticsResponse(
                                GameId: dto.GameId,
                                Title: dto.Title,
                                Status: dto.Status,
                                MaxScore: dto.MaxScore,
                                Difficulty: dto.Difficulty,
                                Plays: plays);
                }

                /// <summary>Turns one bar of the score distribution into a response.</summary>
                /// <param name="dto">The interval from the application layer.</param>
                /// <returns>The response.</returns>
                public static ScoreIntervalResponse ToResponse(ScoreIntervalDto dto)
                {
                        return new ScoreIntervalResponse(
                                LowerBound: dto.LowerBound,
                                UpperBound: dto.UpperBound,
                                PlayCount: dto.PlayCount);
                }

                /// <summary>Turns one item's numbers into a response.</summary>
                /// <param name="dto">The item from the application layer.</param>
                /// <returns>The response.</returns>
                public static ItemStatisticsResponse ToResponse(ItemStatisticsDto dto)
                {
                        return new ItemStatisticsResponse(
                                ItemId: dto.ItemId,
                                Name: dto.Name,
                                CorrectTotal: dto.CorrectTotal,
                                WrongTotal: dto.WrongTotal,
                                WrongPercent: dto.WrongPercent);
                }

                /// <summary>Turns one age group into a response.</summary>
                /// <param name="dto">The age group from the application layer.</param>
                /// <returns>The response.</returns>
                public static AgeGroupStatisticsResponse ToResponse(AgeGroupStatisticsDto dto)
                {
                        return new AgeGroupStatisticsResponse(
                                Label: dto.Label,
                                MinAge: dto.MinAge,
                                MaxAge: dto.MaxAge,
                                TotalPlays: dto.TotalPlays,
                                AverageScore: dto.AverageScore,
                                Top10Percent: dto.Top10Percent,
                                FirstPlacePercent: dto.FirstPlacePercent,
                                MaxScorePercent: dto.MaxScorePercent);
                }
        }
}

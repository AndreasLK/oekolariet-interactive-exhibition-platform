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
                                MedianScore: dto.Plays.MedianScore,
                                BestScore: dto.Plays.BestScore,
                                Top1RatePercent: dto.Plays.Top1RatePercent,
                                Top10RatePercent: dto.Plays.Top10RatePercent,
                                AgeGroups: dto.Plays.AgeGroups.Select(selector: ToResponse).ToList());

                        return new GameStatisticsResponse(
                                GameId: dto.GameId,
                                Title: dto.Title,
                                Status: dto.Status,
                                MaxScore: dto.MaxScore,
                                Difficulty: dto.Difficulty,
                                Plays: plays);
                }

                /// <summary>Turns one age group from the application layer into a response for the editor.</summary>
                /// <param name="dto">The age group from the application layer.</param>
                /// <returns>The response.</returns>
                public static AgeGroupStatisticsResponse ToResponse(AgeGroupStatisticsDto dto)
                {
                        return new AgeGroupStatisticsResponse(
                                Label: dto.Label,
                                MinAge: dto.MinAge,
                                MaxAge: dto.MaxAge,
                                TotalPlays: dto.TotalPlays,
                                AverageScore: dto.AverageScore);
                }
        }
}

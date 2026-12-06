using EditorService.Sdk.Statistics.Responses;

/// <summary>
/// How the visitors played a game.
/// </summary>
/// <param name="TotalPlays">How many times the game was played.</param>
/// <param name="AverageScore">The average score. May be below zero.</param>
/// <param name="MaxScoreCount">How many plays reached the max score.</param>
/// <param name="MaxScorePercent">How many percent of the plays reached the max score.</param>
/// <param name="Top10Count">How many plays made it into the top 10.</param>
/// <param name="Top10Percent">How many percent of the plays made it into the top 10.</param>
/// <param name="FirstPlaceCount">How many plays took first place.</param>
/// <param name="FirstPlacePercent">How many percent of the plays took first place.</param>
/// <param name="ScoreDistribution">10 intervals from 0 to the max score.</param>
/// <param name="Items">How each item was sorted, hardest first.</param>
/// <param name="AgeGroups">The numbers for each age group.</param>
public sealed record PlayStatisticsResponse(
        int TotalPlays,
        double AverageScore,
        int MaxScoreCount,
        double MaxScorePercent,
        int Top10Count,
        double Top10Percent,
        int FirstPlaceCount,
        double FirstPlacePercent,
        IReadOnlyList<ScoreIntervalResponse> ScoreDistribution,
        IReadOnlyList<ItemStatisticsResponse> Items,
        IReadOnlyList<AgeGroupStatisticsResponse> AgeGroups);

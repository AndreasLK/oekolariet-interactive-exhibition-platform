/// <summary>
/// How one age group did in a game.
/// </summary>
/// <param name="Label">The name of the age group, e.g. "10-12".</param>
/// <param name="MinAge">The youngest age in the group, or null if there is no lower limit.</param>
/// <param name="MaxAge">The oldest age in the group, or null if there is no upper limit.</param>
/// <param name="TotalPlays">How many times the group played the game.</param>
/// <param name="AverageScore">The group's average score.</param>
/// <param name="Top10Percent">How many percent of the group's plays made it into the top 10.</param>
/// <param name="FirstPlacePercent">How many percent of the group's plays took first place.</param>
/// <param name="MaxScorePercent">How many percent of the group's plays reached the max score.</param>
public sealed record AgeGroupStatisticsResponse(
        string Label,
        int? MinAge,
        int? MaxAge,
        int TotalPlays,
        double AverageScore,
        double Top10Percent,
        double FirstPlacePercent,
        double MaxScorePercent);

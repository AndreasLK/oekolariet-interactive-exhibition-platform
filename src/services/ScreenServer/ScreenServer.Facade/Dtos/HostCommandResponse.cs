namespace ScreenServer.Facade.Dtos;

/// <summary>
/// Represents the host-resolved result written back into the Kiosk UI session state and <c>DataSources</c>.
/// </summary>
/// <param name="Succeeded">Whether the host command completed without fatal validation errors.</param>
/// <param name="IsOffline">Live Hub connectivity status after executing the command.</param>
/// <param name="StateUpdates">Key-value pairs to merge into <c>JsonUiSessionState</c>.</param>
/// <param name="DataSources">Named data collections (e.g., <c>leaderboard</c>) to update in <c>JsonUiRenderer.DataSources</c>.</param>
/// <param name="ErrorMessage">Optional error message when <paramref name="Succeeded"/> is false.</param>
public sealed record HostCommandResponse(
        bool Succeeded,
        bool IsOffline,
        IReadOnlyDictionary<string, object?> StateUpdates,
        IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>> DataSources,
        string? ErrorMessage = null);


namespace ScreenServer.Kiosk.Models;

/// <summary>
/// Host-resolved command result applied back into the active <c>JsonUiRenderer</c> session.
/// </summary>
/// <param name="Succeeded">Whether the command succeeded.</param>
/// <param name="IsOffline">Live Hub connectivity state after command execution.</param>
/// <param name="StateUpdates">State keys to merge into <c>JsonUiSessionState</c>.</param>
/// <param name="DataSources">Data source collections to update on <c>JsonUiRenderer</c>.</param>
/// <param name="ErrorMessage">Optional error summary.</param>
public sealed record KioskHostCommandResponse(
        bool Succeeded,
        bool IsOffline,
        IReadOnlyDictionary<string, object?> StateUpdates,
        IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object>>> DataSources,
        string? ErrorMessage = null);

namespace ScreenServer.Facade.Dtos;

/// <summary>
/// Represents an incoming <c>JsonUiHostCommand</c> forwarded from the Kiosk UI to the Screen Server host.
/// </summary>
/// <param name="Command">Logical host command name (e.g., <c>SubmitScore</c>, <c>FetchLeaderboard</c>, <c>FetchStats</c>).</param>
/// <param name="Payload">Optional key-value payload collected from the UI session state.</param>
public sealed record HostCommandRequest(
        string Command,
        IReadOnlyDictionary<string, object?>? Payload);


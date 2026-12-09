namespace ScreenServer.Kiosk.Models;

/// <summary>
/// Host command request forwarded from <c>JsonUiRenderer.OnHostCommand</c> to the Screen Server host.
/// </summary>
/// <param name="Command">Logical command name.</param>
/// <param name="Payload">Optional state payload.</param>
public sealed record KioskHostCommandRequest(
        string Command,
        IReadOnlyDictionary<string, object?>? Payload);


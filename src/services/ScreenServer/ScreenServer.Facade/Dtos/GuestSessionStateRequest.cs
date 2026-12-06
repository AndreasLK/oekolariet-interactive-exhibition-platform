namespace ScreenServer.Facade.Dtos;

/// <summary>
/// Reports whether a guest is actively interacting with the kiosk so non-forced updates can defer safely.
/// </summary>
/// <param name="IsGuestActive">True when a guest is mid-game and non-forced UI swaps should be deferred.</param>
public sealed record GuestSessionStateRequest(bool IsGuestActive);


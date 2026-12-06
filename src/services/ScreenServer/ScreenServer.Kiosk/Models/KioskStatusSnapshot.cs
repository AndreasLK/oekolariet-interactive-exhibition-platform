namespace ScreenServer.Kiosk.Models;

/// <summary>
/// Live runtime status snapshot polled from the Screen Server host.
/// </summary>
/// <param name="IsHubOffline">Whether the central Hub Highscore Service is offline.</param>
/// <param name="PackageVersion">Current active package version on disk.</param>
/// <param name="ActiveBundleChecksum">Current active bundle checksum.</param>
public sealed record KioskStatusSnapshot(
        bool IsHubOffline,
        long PackageVersion,
        string? ActiveBundleChecksum);


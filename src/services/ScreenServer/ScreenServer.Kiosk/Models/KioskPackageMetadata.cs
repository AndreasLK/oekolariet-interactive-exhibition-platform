namespace ScreenServer.Kiosk.Models;

/// <summary>
/// Metadata header for the active UI package returned by the Screen Server host.
/// </summary>
/// <param name="BundleChecksum">Canonical SHA-256 checksum of the active bundle.</param>
/// <param name="SequenceVersion">Monotonic deployment sequence version.</param>
public sealed record KioskPackageMetadata(string BundleChecksum, long SequenceVersion);


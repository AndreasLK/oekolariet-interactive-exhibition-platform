namespace ScreenServer.Facade.Dtos;

/// <summary>
/// Represents the live operational status of the Screen Server polled by the Kiosk UI.
/// </summary>
/// <param name="NodeId">Configured node identifier.</param>
/// <param name="ScreenId">Enrolled Screen Manager identifier, if enrolled.</param>
/// <param name="RegistrationStatus">Current Screen Manager registration status.</param>
/// <param name="IsHubOffline">Whether the central Hub Highscore Service is currently unreachable or in cooldown.</param>
/// <param name="LastHubFailureUtc">UTC timestamp of the most recent Hub communication failure, if any.</param>
/// <param name="ActiveBundleChecksum">SHA-256 checksum of the active UI package, if loaded.</param>
/// <param name="PackageVersion">Monotonic version of the active UI package.</param>
/// <param name="HasPendingActivation">Whether a newer package is staged and waiting for the current guest session to end.</param>
/// <param name="CanAcceptChanges">Whether the kiosk is idle and ready to accept non-forced UI updates.</param>
public sealed record ScreenRuntimeStatus(
        string NodeId,
        Guid? ScreenId,
        string RegistrationStatus,
        bool IsHubOffline,
        DateTimeOffset? LastHubFailureUtc,
        string? ActiveBundleChecksum,
        long PackageVersion,
        bool HasPendingActivation,
        bool CanAcceptChanges);


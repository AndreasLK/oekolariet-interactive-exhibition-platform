namespace ScreenServer.Facade.Dtos;

/// <summary>
/// Summarizes the outcome of validating, staging, and activating a UI bundle package.
/// </summary>
/// <param name="Succeeded">Whether the package was accepted and durably staged.</param>
/// <param name="ActivatedImmediately">Whether the package was immediately flipped as active (false when deferred for an active guest).</param>
/// <param name="PackageVersion">Monotonic version assigned to the staged or active package.</param>
/// <param name="BundleChecksum">Checksum of the deployed bundle.</param>
/// <param name="Message">Human-readable deployment confirmation or error summary.</param>
public sealed record DeployPackageResult(
        bool Succeeded,
        bool ActivatedImmediately,
        long PackageVersion,
        string? BundleChecksum,
        string Message);


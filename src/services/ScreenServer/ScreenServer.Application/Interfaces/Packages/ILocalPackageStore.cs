namespace ScreenServer.Application.Interfaces.Packages;

using ScreenServer.Domain.Entities;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Manages local persistent storage, integrity verification, and atomic activation of UI packages.
/// </summary>
public interface ILocalPackageStore
{
        /// <summary>
        /// Gets the currently active UI package snapshot, or null if no package is loaded.
        /// </summary>
        public ActivePackageSnapshot? CurrentPackage { get; }

        /// <summary>
        /// Gets the monotonic version of the active UI package.
        /// </summary>
        public long ActivePackageVersion { get; }

        /// <summary>
        /// Gets whether a newer validated package is staged and awaiting guest idle state to activate.
        /// </summary>
        public bool HasPendingActivation { get; }

        /// <summary>
        /// Gets whether a guest is currently mid-session, deferring non-forced package swaps.
        /// </summary>
        public bool IsGuestActive { get; }

        /// <summary>
        /// Loads and verifies the persisted active package from disk during host startup.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous initialization.</returns>
        public Task InitializeFromDiskAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Validates, stages, and atomically applies (or defers) an incoming UI package.
        /// </summary>
        /// <param name="package">The incoming raw package.</param>
        /// <param name="force">True to activate immediately even when a guest is active.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A deployment confirmation summary.</returns>
        public Task<DeployPackageResult> DeployAsync(
                ScreenBundlePackage package,
                bool force,
                CancellationToken cancellationToken);

        /// <summary>
        /// Updates the guest-active state and commits any deferred package when the kiosk becomes idle.
        /// </summary>
        /// <param name="isGuestActive">True when a guest is actively playing.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous state update.</returns>
        public Task SetGuestActiveAsync(bool isGuestActive, CancellationToken cancellationToken);

        /// <summary>
        /// Resolves the local file path and content type for a cached asset in the active package.
        /// </summary>
        /// <param name="imageId">The requested image identifier.</param>
        /// <returns>A tuple of file path and MIME content type if present; otherwise null.</returns>
        public (string FilePath, string ContentType)? TryGetActiveAssetFile(Guid imageId);
}


namespace ScreenServer.Tests.TestDoubles;

using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Domain.Entities;
using ScreenServer.Facade.Dtos;

/// <summary>
/// Minimal in-memory <see cref="ILocalPackageStore"/> test double that exposes a configurable active package snapshot.
/// </summary>
internal sealed class StubLocalPackageStore : ILocalPackageStore
{
        /// <summary>
        /// Initializes a new instance of <see cref="StubLocalPackageStore"/>.
        /// </summary>
        /// <param name="currentPackage">Optional active package snapshot returned by <see cref="CurrentPackage"/>.</param>
        public StubLocalPackageStore(ActivePackageSnapshot? currentPackage = null)
        {
                this.CurrentPackage = currentPackage;
        }

        /// <inheritdoc />
        public ActivePackageSnapshot? CurrentPackage { get; }

        /// <inheritdoc />
        public long ActivePackageVersion => this.CurrentPackage?.Package.SequenceVersion ?? 0;

        /// <inheritdoc />
        public bool HasPendingActivation => false;

        /// <inheritdoc />
        public bool IsGuestActive => false;

        /// <inheritdoc />
        public Task InitializeFromDiskAsync(CancellationToken cancellationToken)
        {
                // No disk I/O is needed in unit tests.
                return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<DeployPackageResult> DeployAsync(
                ScreenBundlePackage package,
                bool force,
                CancellationToken cancellationToken)
        {
                throw new NotSupportedException(message: "DeployAsync is not used by StubLocalPackageStore.");
        }

        /// <inheritdoc />
        public Task SetGuestActiveAsync(bool isGuestActive, CancellationToken cancellationToken)
        {
                // Guest state is not tracked by this minimal stub.
                return Task.CompletedTask;
        }

        /// <inheritdoc />
        public (string FilePath, string ContentType)? TryGetActiveAssetFile(Guid imageId)
        {
                return null;
        }
}


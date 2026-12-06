namespace ScreenServer.Application.Interfaces.ScreenManager;

using ScreenServer.Domain.Entities;

/// <summary>
/// Atomically persists and loads the Screen Manager enrollment identity and bearer secret.
/// </summary>
public interface IScreenIdentityStore
{
        /// <summary>
        /// Loads the persisted Screen Manager identity from disk, or returns null if not yet enrolled.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The persisted identity if present; otherwise null.</returns>
        public Task<ScreenManagerIdentity?> LoadAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Atomically persists the Screen Manager identity to disk.
        /// </summary>
        /// <param name="identity">The identity to persist.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public Task SaveAsync(ScreenManagerIdentity identity, CancellationToken cancellationToken);
}


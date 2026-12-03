namespace ScreenManagerService.Application.Interfaces;

/// <summary>
/// Notifies downstream observers when screens transition offline.
/// </summary>
/// <remarks>
/// Non-standard best-effort webhook notification: Invoked by the background health monitor worker after
/// <see cref="Repositories.IScreenRepository.MarkExpiredScreensOfflineAsync"/> transitions one or more screens
/// from <c>Online</c> to <c>Offline</c>, allowing external tools such as the UI Editor to reflect offline kiosks
/// without deploying a message broker or event bus.
/// <para>
/// What we gain (Pros): Lightweight push notification to the UI Editor with zero broker infrastructure.
/// What we lose (Cons): Best-effort delivery without durable retries if the downstream webhook is temporarily unreachable.
/// </para>
/// </remarks>
public interface IScreenStatusNotifier
{
        /// <summary>
        /// Notifies configured observers that the specified screens transitioned to offline at <paramref name="detectedAtUtc"/>.
        /// </summary>
        /// <param name="screenIds">The identifiers of screens that expired during the sweep.</param>
        /// <param name="detectedAtUtc">The UTC timestamp when the offline sweep detected the expiration.</param>
        /// <param name="cancellationToken">A token to cancel outbound notifications.</param>
        /// <returns>A task representing the asynchronous notification operation.</returns>
        public Task NotifyScreensOfflineAsync(IReadOnlyList<Guid> screenIds, DateTimeOffset detectedAtUtc, CancellationToken cancellationToken = default);
}


namespace ScreenManagerService.Domain.Enums;

/// <summary>
/// Represents whether an approved screen is actively checking in within the configured heartbeat timeout window.
/// </summary>
/// <remarks>
/// Non-standard dual state machine: Separates volatile runtime liveness (<see cref="ScreenPresenceStatus"/>) from administrative trust (<see cref="ScreenRegistrationStatus"/>) instead of folding online/offline and pending/approved/revoked into one combined enum.
/// <para>What we gain (Pros): High-frequency heartbeat transitions (<see cref="Online"/> ↔ <see cref="Offline"/>) never overwrite or risk administrative approval/revocation state, and background offline sweeps can index <see cref="Entities.Screen.PresenceStatus"/> cleanly. What we lose (Cons): Consumers must inspect both statuses (or call <see cref="Entities.Screen.ResolveEffectivePresence"/>) because an <see cref="Online"/> persisted flag is meaningless unless registration is <see cref="ScreenRegistrationStatus.Approved"/>.</para>
/// </remarks>
public enum ScreenPresenceStatus
{
        /// <summary>
        /// Screen has not sent a heartbeat within the configured timeout window, has never pinged,
        /// or has been administratively revoked.
        /// </summary>
        Offline = 0,

        /// <summary>
        /// Screen is approved and has sent a heartbeat within the active timeout window.
        /// </summary>
        Online = 1
}


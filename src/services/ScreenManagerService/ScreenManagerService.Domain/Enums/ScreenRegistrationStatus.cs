namespace ScreenManagerService.Domain.Enums;

/// <summary>
/// Represents the administrative trust and approval lifecycle of an enrolled exhibition screen.
/// </summary>
/// <remarks>
/// Non-standard dual state machine: Tracks operator-controlled enrollment trust (<see cref="ScreenRegistrationStatus"/>) independently from transient network liveness (<see cref="ScreenPresenceStatus"/>) instead of merging trust and connectivity into a single status enum.
/// <para>What we gain (Pros): Screens remain <see cref="Approved"/> across power cycles or network outages without requiring re-approval, and revoking a compromised screen immediately blocks authentication and forces presence <see cref="ScreenPresenceStatus.Offline"/>. What we lose (Cons): Every authorization-sensitive operation must verify <see cref="Approved"/> explicitly alongside presence/readiness rather than checking a single status value.</para>
/// </remarks>
public enum ScreenRegistrationStatus
{
        /// <summary>
        /// Screen has self-enrolled and received its initial secret, and is awaiting administrator approval before it can heartbeat, stream assets, or receive commands.
        /// </summary>
        Pending = 0,

        /// <summary>
        /// Screen has been approved by an administrator to authenticate, report heartbeats, stream allowlisted assets, and receive forwarded or queued commands.
        /// </summary>
        Approved = 1,

        /// <summary>
        /// Screen access has been revoked by an administrator; authentication, heartbeats, and asset streaming are rejected until explicitly re-approved.
        /// </summary>
        Revoked = 2
}


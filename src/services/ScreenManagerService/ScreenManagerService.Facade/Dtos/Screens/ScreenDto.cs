namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Full administrative view of a registered exhibition screen, its hardware specs, network addresses, and live presence status.
/// </summary>
/// <remarks>
/// <paramref name="PresenceStatus"/> is resolved dynamically at query time from <paramref name="LastHeartbeatUtc"/> against
/// the configured heartbeat timeout window rather than stored as a stale flag.
/// <para>
/// Non-standard wire enum representation: <paramref name="RegistrationStatus"/> and <paramref name="PresenceStatus"/> use
/// canonical strings instead of Domain enum types so <c>ScreenManagerService.Facade</c> stays decoupled from Domain.
/// What we gain (Pros): Independent contract assembly and clean JSON wire representation. What we lose (Cons): No compile-time enum exhaustiveness checks.
/// </para>
/// </remarks>
/// <param name="ScreenId">Unique server-assigned identifier of the screen.</param>
/// <param name="NodeId">Stable hardware or node identifier provided by the screen during enrollment.</param>
/// <param name="MacAddress">Normalized MAC address of the screen's primary network interface, or <see langword="null"/> if not reported.</param>
/// <param name="Name">Human-readable administrative display name, or <see langword="null"/> if unnamed.</param>
/// <param name="Location">Physical exhibition zone or room placement, or <see langword="null"/> if unassigned.</param>
/// <param name="RegistrationStatus">
/// Administrative lifecycle state: <c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>.
/// </param>
/// <param name="PresenceStatus">
/// Computed connectivity state: <c>"Online"</c> when a heartbeat arrived within the timeout window, otherwise <c>"Offline"</c>.
/// </param>
/// <param name="PublicIpAddress">
/// Public IP address observed from the screen's latest heartbeat request, or <see langword="null"/> before its first heartbeat.
/// </param>
/// <param name="LocalIpAddress">LAN IP address self-reported by the screen, or <see langword="null"/> if omitted.</param>
/// <param name="ReachableBaseUrl">
/// Direct HTTP(S) base URL on the exhibition LAN/VPN used for synchronous request forwarding, or <see langword="null"/> if unreachable directly.
/// </param>
/// <param name="Specs">Hardware, display, and runtime specifications reported by the screen (individual properties may be <see langword="null"/>).</param>
/// <param name="LastHeartbeatUtc">UTC timestamp of the most recent accepted heartbeat, or <see langword="null"/> if the screen has never heartbeated.</param>
/// <param name="CreatedAtUtc">UTC timestamp when the screen first enrolled.</param>
/// <param name="UpdatedAtUtc">UTC timestamp of the latest metadata, status, or telemetry update.</param>
/// <param name="ApprovedAtUtc">UTC timestamp when an administrator approved the screen, or <see langword="null"/> while pending or never approved.</param>
/// <param name="RevokedAtUtc">UTC timestamp when the screen was revoked, or <see langword="null"/> if never revoked (or cleared on re-approval).</param>
/// <param name="CanAcceptChanges">
/// Indicates whether the screen is currently idle and ready for non-forced updates (<see langword="true"/>) or mid-session (<see langword="false"/>).
/// </param>
/// <param name="ReadinessUpdatedAtUtc">
/// UTC timestamp when <paramref name="CanAcceptChanges"/> was last updated by a heartbeat, or <see langword="null"/> before any readiness report.
/// </param>
public sealed record ScreenDto(
        Guid ScreenId,
        string NodeId,
        string? MacAddress,
        string? Name,
        string? Location,
        string RegistrationStatus,
        string PresenceStatus,
        string? PublicIpAddress,
        string? LocalIpAddress,
        string? ReachableBaseUrl,
        ScreenSpecsDto Specs,
        DateTimeOffset? LastHeartbeatUtc,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc,
        DateTimeOffset? ApprovedAtUtc,
        DateTimeOffset? RevokedAtUtc,
        bool CanAcceptChanges = true,
        DateTimeOffset? ReadinessUpdatedAtUtc = null);


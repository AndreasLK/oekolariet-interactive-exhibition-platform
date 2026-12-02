using ScreenManagerService.Sdk.Models.Screens.Requests;

namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Full administrative view of a registered screen, its hardware specs, network addresses, and live presence status.
/// </summary>
/// <remarks>
/// Returned by single-screen queries, list items, approve/revoke transitions, and metadata updates.
/// <paramref name="PresenceStatus"/> is computed dynamically on the server from <paramref name="LastHeartbeatUtc"/>
/// against the heartbeat timeout window.
/// <para>
/// Non-standard contract separation: Mirrors <c>ScreenDto</c> in <c>ScreenManagerService.Facade</c> using the SDK's
/// <see cref="Requests.ScreenSpecsContract"/> so SDK consumers have zero dependency on <c>ScreenManagerService.Facade</c>.
/// What we gain (Pros): Clean standalone SDK package boundary for Blazor WASM and external services. What we lose (Cons):
/// Explicit API-layer mapping between Facade DTOs and SDK responses.
/// </para>
/// </remarks>
/// <param name="ScreenId">Unique server-assigned identifier of the screen.</param>
/// <param name="NodeId">Stable hardware or logical node identifier supplied at enrollment.</param>
/// <param name="MacAddress">Normalized MAC address of the screen's primary interface, or <see langword="null"/> if unreported.</param>
/// <param name="Name">Human-readable administrative display name, or <see langword="null"/> if unnamed.</param>
/// <param name="Location">Physical exhibition zone or room placement, or <see langword="null"/> if unassigned.</param>
/// <param name="RegistrationStatus">Administrative lifecycle state: <c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>.</param>
/// <param name="PresenceStatus">Computed connectivity state: <c>"Online"</c> or <c>"Offline"</c>.</param>
/// <param name="PublicIpAddress">Public IP address observed on the most recent heartbeat, or <see langword="null"/> before first heartbeat.</param>
/// <param name="LocalIpAddress">Self-reported LAN IP address, or <see langword="null"/> if omitted.</param>
/// <param name="ReachableBaseUrl">Direct HTTP(S) base URL on the LAN/VPN for synchronous forwarding, or <see langword="null"/> when unreachable directly.</param>
/// <param name="Specs">Hardware, display, and runtime specifications (individual inner fields may be <see langword="null"/>).</param>
/// <param name="LastHeartbeatUtc">UTC timestamp of the latest accepted heartbeat, or <see langword="null"/> if never recorded.</param>
/// <param name="CreatedAtUtc">UTC timestamp when the screen first enrolled.</param>
/// <param name="UpdatedAtUtc">UTC timestamp of the most recent status, metadata, or telemetry change.</param>
/// <param name="ApprovedAtUtc">UTC timestamp when approved, or <see langword="null"/> while pending or never approved.</param>
/// <param name="RevokedAtUtc">UTC timestamp when revoked, or <see langword="null"/> if never revoked (or cleared upon re-approval).</param>
/// <param name="CanAcceptChanges">
/// Indicates whether the screen is currently idle and ready for non-forced updates (<see langword="true"/>) or busy mid-session (<see langword="false"/>).
/// </param>
/// <param name="ReadinessUpdatedAtUtc">
/// UTC timestamp when <paramref name="CanAcceptChanges"/> was last updated by a heartbeat, or <see langword="null"/> before any readiness report.
/// </param>
public sealed record ScreenResponse(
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
        ScreenSpecsContract Specs,
        DateTimeOffset? LastHeartbeatUtc,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset UpdatedAtUtc,
        DateTimeOffset? ApprovedAtUtc,
        DateTimeOffset? RevokedAtUtc,
        bool CanAcceptChanges = true,
        DateTimeOffset? ReadinessUpdatedAtUtc = null);


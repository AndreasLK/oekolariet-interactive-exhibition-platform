using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to idempotently enroll an exhibition screen or refresh an existing pending enrollment.
/// </summary>
/// <remarks>
/// Matching semantics: Screens are deduplicated by <paramref name="NodeId"/> (or <paramref name="MacAddress"/>).
/// Only the initial creation returns a plaintext secret; subsequent calls refresh metadata only while the screen remains
/// <c>Pending</c>, leaving <c>Approved</c> or <c>Revoked</c> statuses intact and returning <see langword="null"/> for the secret.
/// <para>
/// What we gain (Pros): Plug-and-play kiosk startup retries cannot duplicate screens or hijack approved screen metadata.
/// What we lose (Cons): Unapproved enrollment retries cannot alter <paramref name="NodeId"/> once claimed.
/// </para>
/// </remarks>
/// <param name="NodeId">Required stable hardware or node identifier for the screen.</param>
/// <param name="MacAddress">Optional primary network interface MAC address used for deduplication and endpoint lookup.</param>
/// <param name="Name">Optional initial administrative display name; <see langword="null"/> if unnamed.</param>
/// <param name="Location">Optional exhibition room or installation location; <see langword="null"/> if unassigned.</param>
/// <param name="LocalIpAddress">Optional LAN IP address reported at boot; <see langword="null"/> if unknown.</param>
/// <param name="ReachableBaseUrl">Optional directly reachable HTTP(S) base URL on the LAN/VPN; <see langword="null"/> if unreachable.</param>
/// <param name="Specs">Optional initial hardware and display specifications; <see langword="null"/> if omitted.</param>
public sealed record EnrollScreenRequest(
        string NodeId,
        string? MacAddress,
        string? Name,
        string? Location,
        string? LocalIpAddress,
        string? ReachableBaseUrl,
        ScreenSpecsDto? Specs);


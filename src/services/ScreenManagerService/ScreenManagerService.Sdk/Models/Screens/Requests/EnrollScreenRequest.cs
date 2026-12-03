namespace ScreenManagerService.Sdk.Models.Screens.Requests;

/// <summary>
/// Wire request payload for <c>POST /api/v1/screens/enroll</c>.
/// </summary>
/// <remarks>
/// Sent anonymously by an exhibition screen on startup to register itself or confirm its existing enrollment.
/// Deduplication relies on <paramref name="NodeId"/> (or <paramref name="MacAddress"/>); only the very first
/// registration issues a plaintext secret in <see cref="Responses.EnrollScreenResponse.Secret"/>.
/// <para>
/// What we gain (Pros): Screens can boot and retry enrollment idempotently without pre-provisioned secrets.
/// What we lose (Cons): Newly enrolled screens remain in <c>"Pending"</c> state until explicitly approved by an
/// administrator.
/// </para>
/// </remarks>
/// <param name="NodeId">Required stable hardware or logical node identifier for the screen.</param>
/// <param name="MacAddress">Optional primary network interface MAC address used for deduplication and endpoint resolution.</param>
/// <param name="Name">Optional initial administrative display name; <see langword="null"/> if unnamed.</param>
/// <param name="Location">Optional physical exhibition room or zone; <see langword="null"/> if unassigned.</param>
/// <param name="LocalIpAddress">Optional LAN IP address observed by the screen at startup; <see langword="null"/> if unknown.</param>
/// <param name="ReachableBaseUrl">Optional directly reachable HTTP(S) base URL on the LAN/VPN; <see langword="null"/> if queue-only.</param>
/// <param name="Specs">Optional initial hardware, display, and runtime specifications; <see langword="null"/> when omitted.</param>
public sealed record EnrollScreenRequest(
        string NodeId,
        string? MacAddress,
        string? Name,
        string? Location,
        string? LocalIpAddress,
        string? ReachableBaseUrl,
        ScreenSpecsContract? Specs);


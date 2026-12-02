namespace ScreenManagerService.Sdk.Models.Screens.Requests;

/// <summary>
/// Wire request payload for <c>POST /api/v1/screens/{id}/forward</c> to send a command directly to a screen or queue it.
/// </summary>
/// <remarks>
/// Non-standard contract separation: Unlike <c>DispatchScreenRequest</c> in <c>ScreenManagerService.Facade</c>,
/// this wire model omits <c>ScreenId</c> (taken from the route) and allows nullable <paramref name="Method"/> and
/// <paramref name="DeliveryMode"/> so callers can rely on server defaults (<c>"POST"</c> and
/// <c>"DirectWithQueueFallback"</c>).
/// <para>
/// What we gain (Pros): Concise HTTP request payloads without redundant route IDs or required boilerplate defaults.
/// What we lose (Cons): Explicit mapping into the normalized Facade command inside the API endpoint.
/// Intentionally resides in <c>Models.Screens.Requests</c> alongside other screen request contracts so consumers need
/// fewer <c>using</c> directives.
/// </para>
/// </remarks>
/// <param name="CommandType">Logical command type (for example, <c>UpdateUi</c> or <c>Reload</c>) interpreted by the screen runtime.</param>
/// <param name="Method">HTTP method to execute on the screen API (for example, <c>POST</c> or <c>PUT</c>); defaults to <c>"POST"</c> when <see langword="null"/>.</param>
/// <param name="TargetPath">Relative target path on the screen API (for example, <c>/api/ui/apply</c>).</param>
/// <param name="PayloadJson">Optional serialized JSON request body; <see langword="null"/> when no payload is needed.</param>
/// <param name="Headers">Optional HTTP headers forwarded to the screen; <see langword="null"/> when no extra headers are required.</param>
/// <param name="DeliveryMode">
/// Delivery strategy: <c>"DirectWithQueueFallback"</c> (default when <see langword="null"/>), <c>"DirectOnly"</c>,
/// or <c>"QueueOnly"</c>.
/// </param>
/// <param name="TtlSeconds">Optional command expiration TTL in seconds when queued; <see langword="null"/> uses the server default TTL.</param>
/// <param name="Force">
/// When <see langword="true"/>, bypasses the screen's <c>CanAcceptChanges</c> readiness gate so urgent
/// maintenance or emergency resets are delivered immediately even if a child is mid-session.
/// </param>
/// <param name="AllowedImageIds">
/// Optional ContentService image identifiers to set as the screen's active asset allowlist.
/// When non-null, replaces the screen's existing allowlist before forwarding (preventing 403 races on immediate asset fetches);
/// when <see langword="null"/>, preserves the existing allowlist.
/// </param>
public sealed record ForwardScreenRequest(
        string CommandType,
        string? Method,
        string TargetPath,
        string? PayloadJson,
        IReadOnlyDictionary<string, string>? Headers,
        string? DeliveryMode,
        int? TtlSeconds,
        bool Force = false,
        IReadOnlyList<Guid>? AllowedImageIds = null);


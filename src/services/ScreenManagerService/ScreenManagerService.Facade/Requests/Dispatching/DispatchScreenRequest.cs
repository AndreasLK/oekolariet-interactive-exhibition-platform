namespace ScreenManagerService.Facade.Requests;

/// <summary>
/// Application-layer command to forward an HTTP request directly to an approved screen or queue it for off-LAN / deferred delivery.
/// </summary>
/// <remarks>
/// Non-standard contract separation: Unlike the HTTP body (<c>ForwardScreenRequest</c> in <c>ScreenManagerService.Sdk</c>),
/// this Facade command binds <paramref name="ScreenId"/> from the route and normalizes <paramref name="HttpMethod"/> and
/// <paramref name="DeliveryMode"/> before invoking the handler.
/// <para>
/// What we gain (Pros): Application handlers receive a single validated command without depending on HTTP route binding.
/// What we lose (Cons): Explicit mapping between SDK wire requests and Facade commands in the API endpoint.
/// </para>
/// </remarks>
/// <param name="ScreenId">The target screen identifier.</param>
/// <param name="CommandType">Logical command type (for example, <c>UpdateUi</c> or <c>Reload</c>).</param>
/// <param name="HttpMethod">HTTP method to execute on the screen API (for example, <c>POST</c> or <c>PUT</c>).</param>
/// <param name="TargetPath">Relative target path on the screen API.</param>
/// <param name="PayloadJson">Optional JSON request payload; <see langword="null"/> when no request body is needed.</param>
/// <param name="Headers">Optional HTTP headers to forward to the screen; <see langword="null"/> when no custom headers are required.</param>
/// <param name="DeliveryMode">
/// Delivery strategy: <c>"DirectWithQueueFallback"</c> (try LAN HTTP then queue), <c>"DirectOnly"</c> (fail if unreachable or busy),
/// or <c>"QueueOnly"</c> (persist immediately for next heartbeat).
/// </param>
/// <param name="TtlSeconds">Optional command expiration TTL in seconds; when <see langword="null"/>, the server applies its configured default TTL.</param>
/// <param name="Force">
/// When <see langword="true"/>, bypasses the screen's <c>CanAcceptChanges</c> readiness gate so urgent
/// maintenance or emergency resets take effect immediately even if a child is mid-session.
/// </param>
/// <param name="AllowedImageIds">
/// Optional ContentService image identifiers to set as the screen's active asset allowlist.
/// When non-null, replaces the screen's existing allowlist before dispatching (preventing 403 races on immediate asset fetches;
/// trade-off: the allowlist remains updated if <c>DirectOnly</c> subsequently fails due to busy state or reachability);
/// when <see langword="null"/>, preserves the current allowlist.
/// </param>
public sealed record DispatchScreenRequest(
        Guid ScreenId,
        string CommandType,
        string HttpMethod,
        string TargetPath,
        string? PayloadJson,
        IReadOnlyDictionary<string, string>? Headers,
        string DeliveryMode,
        int? TtlSeconds,
        bool Force = false,
        IReadOnlyList<Guid>? AllowedImageIds = null);


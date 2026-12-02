namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Wire response payload returned by <c>POST /api/v1/screens/{id}/forward</c>.
/// </summary>
/// <remarks>
/// Discriminated response semantics:
/// <list type="bullet">
/// <item><description><c>200 OK</c> (<paramref name="DeliveredVia"/> == <c>"Direct"</c>): <paramref name="UpstreamStatusCode"/> and <paramref name="ResponseBody"/> reflect the screen's live HTTP reply, while <paramref name="CommandId"/> and <paramref name="CommandStatus"/> are <see langword="null"/>.</description></item>
/// <item><description><c>202 Accepted</c> (<paramref name="DeliveredVia"/> == <c>"Queued"</c>): <paramref name="CommandId"/> and <paramref name="CommandStatus"/> identify the queued command for polling via <c>GET /api/v1/screens/{id}/commands/{commandId}</c>, while <paramref name="UpstreamStatusCode"/> and <paramref name="ResponseBody"/> are <see langword="null"/>.</description></item>
/// </list>
/// <para>
/// What we gain (Pros): Refit deserializes both synchronous <c>200 OK</c> and asynchronous <c>202 Accepted</c> replies
/// into a single strongly-typed model. What we lose (Cons): Callers must branch on <paramref name="DeliveredVia"/> and
/// handle nullable branch-specific properties. Intentionally resides in <c>Models.Screens.Responses</c>.
/// </para>
/// </remarks>
/// <param name="DeliveredVia">Delivery path used: <c>"Direct"</c> or <c>"Queued"</c>.</param>
/// <param name="UpstreamStatusCode">
/// HTTP status code returned by the screen when <paramref name="DeliveredVia"/> is <c>"Direct"</c>;
/// <see langword="null"/> when queued.
/// </param>
/// <param name="ResponseBody">
/// Raw response body returned by the screen when <paramref name="DeliveredVia"/> is <c>"Direct"</c>;
/// <see langword="null"/> when queued or when the screen returned an empty response.
/// </param>
/// <param name="CommandId">
/// Queue command identifier when <paramref name="DeliveredVia"/> is <c>"Queued"</c>;
/// <see langword="null"/> when delivered directly.
/// </param>
/// <param name="CommandStatus">
/// Initial queue status (typically <c>"Pending"</c>) when <paramref name="DeliveredVia"/> is <c>"Queued"</c>;
/// <see langword="null"/> when delivered directly.
/// </param>
public sealed record ForwardScreenResponse(
        string DeliveredVia,
        int? UpstreamStatusCode,
        string? ResponseBody,
        Guid? CommandId,
        string? CommandStatus);


namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Application-layer result of forwarding an HTTP request to an exhibition screen directly or via the command queue.
/// </summary>
/// <remarks>
/// Non-standard contract separation: Instead of sharing one DTO assembly between Application handlers and HTTP callers,
/// <c>ScreenManagerService.Facade</c> defines application-layer DTOs independently of <c>ScreenManagerService.Sdk</c> wire models.
/// <para>
/// What we gain (Pros): Clean separation between internal handler outputs and external HTTP contracts with zero coupling
/// for SDK consumers. What we lose (Cons): Explicit mapping in the API layer and duplicated record shapes.
/// </para>
/// <para>
/// Wire semantics: When <paramref name="DeliveredVia"/> is <c>"Direct"</c>, <paramref name="UpstreamStatusCode"/> and
/// <paramref name="ResponseBody"/> reflect the screen's live HTTP response while <paramref name="CommandId"/> and
/// <paramref name="CommandStatus"/> are <see langword="null"/>. When <paramref name="DeliveredVia"/> is <c>"Queued"</c>,
/// <paramref name="CommandId"/> and <paramref name="CommandStatus"/> identify the enqueued command while
/// <paramref name="UpstreamStatusCode"/> and <paramref name="ResponseBody"/> are <see langword="null"/>.
/// </para>
/// </remarks>
/// <param name="DeliveredVia">Delivery path taken by the dispatcher: <c>"Direct"</c> or <c>"Queued"</c>.</param>
/// <param name="UpstreamStatusCode">
/// HTTP status code returned by the screen when <paramref name="DeliveredVia"/> is <c>"Direct"</c>;
/// <see langword="null"/> when queued for later heartbeat delivery.
/// </param>
/// <param name="ResponseBody">
/// Raw HTTP response body returned by the screen when <paramref name="DeliveredVia"/> is <c>"Direct"</c>;
/// <see langword="null"/> when queued or when the screen returned an empty payload.
/// </param>
/// <param name="CommandId">
/// Identifier of the persisted queue command when <paramref name="DeliveredVia"/> is <c>"Queued"</c>;
/// <see langword="null"/> when delivered directly.
/// </param>
/// <param name="CommandStatus">
/// Initial lifecycle status of the queued command (typically <c>"Pending"</c>) when <paramref name="DeliveredVia"/> is <c>"Queued"</c>;
/// <see langword="null"/> when delivered directly.
/// </param>
public sealed record ForwardResultDto(
        string DeliveredVia,
        int? UpstreamStatusCode,
        string? ResponseBody,
        Guid? CommandId,
        string? CommandStatus);


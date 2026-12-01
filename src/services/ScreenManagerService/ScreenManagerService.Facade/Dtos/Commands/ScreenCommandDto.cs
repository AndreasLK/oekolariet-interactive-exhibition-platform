namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Application-layer representation of a queued, dispatched, or completed screen command.
/// </summary>
/// <remarks>
/// Commands are created when direct HTTP delivery is skipped or fails, leased to the screen during heartbeats,
/// and transitioned to a terminal state via explicit acknowledgment or TTL expiration.
/// <para>
/// Non-standard wire enum representation: <paramref name="Status"/> uses canonical string values rather than a shared
/// Domain enum so <c>ScreenManagerService.Facade</c> has no dependency on Domain types.
/// What we gain (Pros): Decoupled contract assembly and resilient serialization. What we lose (Cons): No compile-time enum checks on DTO properties.
/// </para>
/// </remarks>
/// <param name="CommandId">Unique identifier of the queued command.</param>
/// <param name="ScreenId">Identifier of the target screen that owns this command.</param>
/// <param name="CommandType">Logical command name (for example, <c>UpdateUi</c> or <c>Reload</c>) interpreted by the screen runtime.</param>
/// <param name="HttpMethod">HTTP verb the screen should apply or simulate (for example, <c>POST</c> or <c>PUT</c>).</param>
/// <param name="TargetPath">Relative target path on the screen's local API.</param>
/// <param name="PayloadJson">Optional serialized JSON body for the command; <see langword="null"/> when no payload was provided.</param>
/// <param name="HeadersJson">Optional JSON-serialized dictionary of HTTP headers to include; <see langword="null"/> when no extra headers were set.</param>
/// <param name="Status">
/// Current lifecycle status: <c>"Pending"</c>, <c>"Dispatched"</c>, <c>"Acknowledged"</c>, <c>"Failed"</c>, or <c>"Expired"</c>.
/// </param>
/// <param name="ResultMessage">
/// Optional execution summary or failure detail supplied upon acknowledgment; <see langword="null"/> while pending/dispatched or when omitted.
/// </param>
/// <param name="CreatedAtUtc">UTC timestamp when the command was enqueued.</param>
/// <param name="ExpiresAtUtc">UTC timestamp after which the command expires and will no longer be dispatched.</param>
/// <param name="DispatchedAtUtc">
/// UTC timestamp when the command was last leased to the screen via heartbeat; <see langword="null"/> if never dispatched.
/// </param>
/// <param name="AcknowledgedAtUtc">
/// UTC timestamp when the screen reported completion or failure; <see langword="null"/> until acknowledged.
/// </param>
/// <param name="IsForced">
/// When <see langword="true"/>, bypasses the screen's <c>CanAcceptChanges</c> readiness gate so urgent commands
/// are delivered even while an exhibition visitor is mid-session.
/// </param>
public sealed record ScreenCommandDto(
        Guid CommandId,
        Guid ScreenId,
        string CommandType,
        string HttpMethod,
        string TargetPath,
        string? PayloadJson,
        string? HeadersJson,
        string Status,
        string? ResultMessage,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset ExpiresAtUtc,
        DateTimeOffset? DispatchedAtUtc,
        DateTimeOffset? AcknowledgedAtUtc,
        bool IsForced = false);


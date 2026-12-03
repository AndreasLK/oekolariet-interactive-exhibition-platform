using ScreenManagerService.Domain.Common;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;

namespace ScreenManagerService.Domain.Entities;

/// <summary>
/// Represents a queued off-LAN or deferred command awaiting heartbeat delivery or acknowledgment from a <see cref="Screen"/>.
/// </summary>
/// <remarks>
/// Non-standard command queueing: Stores serialized HTTP-shaped commands in SQL Server for heartbeat polling with lease-based re-dispatch (<see cref="DispatchedAtUtc"/>), TTL expiration (<see cref="ExpiresAtUtc"/>), and visitor-session bypass (<see cref="IsForced"/>) instead of using an external message broker or persistent WebSocket/SignalR push channels.
/// <para>What we gain (Pros): Works reliably behind NAT/firewalls with zero broker infrastructure, preserves exact HTTP semantics (<see cref="HttpMethod"/>, <see cref="TargetPath"/>, <see cref="PayloadJson"/>) across both direct forwarding and queued fallback, and holds non-forced updates while children are playing. What we lose (Cons): Queued delivery latency depends on screen heartbeat cadence, and expired or unacknowledged commands require SQL lease sweeping.</para>
/// </remarks>
public sealed class ScreenCommand
{
        /// <summary>
        /// Initializes an empty <see cref="ScreenCommand"/> instance for EF Core materialization.
        /// </summary>
        private ScreenCommand()
        {
                // Kept private so application code creates validated commands exclusively through Create.
        }

        /// <summary>Gets the unique identifier of this queued command.</summary>
        public Guid CommandId { get; private set; }

        /// <summary>Gets the target <see cref="Screen.ScreenId"/> that will receive and execute this command.</summary>
        public Guid ScreenId { get; private set; }

        /// <summary>Gets the logical command type identifier (e.g., <c>UpdateUi</c> or <c>Reload</c>).</summary>
        public string CommandType { get; private set; } = string.Empty;

        /// <summary>Gets the normalized uppercase HTTP method to execute on the screen API (defaults to <c>POST</c>).</summary>
        public string HttpMethod { get; private set; } = "POST";

        /// <summary>Gets the relative target path on the screen API (e.g., <c>/api/ui/apply</c>).</summary>
        public string TargetPath { get; private set; } = string.Empty;

        /// <summary>Gets the optional serialized JSON request body to forward to the screen.</summary>
        public string? PayloadJson { get; private set; }

        /// <summary>Gets optional serialized HTTP headers to include when the screen executes the command.</summary>
        public string? HeadersJson { get; private set; }

        /// <summary>Gets the current lifecycle status of the command (<c>Pending</c>, <c>Dispatched</c>, <c>Acknowledged</c>, <c>Failed</c>, or <c>Expired</c>).</summary>
        /// <remarks>
        /// <see cref="ScreenCommandStatus.Pending"/>, <see cref="ScreenCommandStatus.Dispatched"/>, <see cref="ScreenCommandStatus.Acknowledged"/>, and <see cref="ScreenCommandStatus.Failed"/> are transitioned via <see cref="Create"/>, <see cref="MarkDispatched"/>, and <see cref="Acknowledge"/> (or batch SQL updates). <see cref="ScreenCommandStatus.Expired"/> is enforced at dispatch query time via <see cref="ExpiresAtUtc"/> and checked in-domain via <see cref="IsExpired"/>.
        /// </remarks>
        public ScreenCommandStatus Status { get; private set; }

        /// <summary>
        /// Gets a value indicating whether this command bypasses the screen's <see cref="Screen.CanAcceptChanges"/> gate.
        /// </summary>
        /// <remarks>
        /// Non-forced commands (<see langword="false"/>) wait in the queue while a screen is busy so a child does not
        /// lose progress mid-game. Forced commands (<see langword="true"/>) are prioritized and delivered immediately on the next
        /// heartbeat or direct forward, overriding the busy state for urgent maintenance or emergency resets.
        /// </remarks>
        public bool IsForced { get; private set; }

        /// <summary>Gets the optional diagnostic or outcome message reported when the screen acknowledged or failed the command.</summary>
        public string? ResultMessage { get; private set; }

        /// <summary>Gets the UTC timestamp when the command was enqueued.</summary>
        public DateTimeOffset CreatedAtUtc { get; private set; }

        /// <summary>Gets the UTC expiration timestamp after which an unacknowledged command is considered expired.</summary>
        public DateTimeOffset ExpiresAtUtc { get; private set; }

        /// <summary>Gets the UTC timestamp when the command was most recently leased/dispatched to the screen, or <see langword="null"/> if still <see cref="ScreenCommandStatus.Pending"/>.</summary>
        public DateTimeOffset? DispatchedAtUtc { get; private set; }

        /// <summary>Gets the UTC timestamp when the screen acknowledged or failed the command, or <see langword="null"/> while unresolved.</summary>
        public DateTimeOffset? AcknowledgedAtUtc { get; private set; }

        /// <summary>
        /// Creates a new <see cref="ScreenCommand"/> in the <see cref="ScreenCommandStatus.Pending"/> state.
        /// </summary>
        /// <param name="screenId">The non-empty target screen identifier.</param>
        /// <param name="commandType">The logical command type (e.g., <c>UpdateUi</c> or <c>Reload</c>).</param>
        /// <param name="httpMethod">The HTTP method to invoke on the screen API; blank values default to <c>POST</c>.</param>
        /// <param name="targetPath">The relative target path on the screen API.</param>
        /// <param name="payloadJson">Optional JSON request payload.</param>
        /// <param name="headersJson">Optional serialized HTTP headers.</param>
        /// <param name="ttlSeconds">Time-to-live in seconds before the command expires; non-positive values fall back to <see cref="DomainConstants.DEFAULT_COMMAND_TTL_SECONDS"/>.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <param name="isForced">When <see langword="true"/>, bypasses the screen's <see cref="Screen.CanAcceptChanges"/> readiness gate.</param>
        /// <param name="commandId">Optional pre-allocated command identifier used to correlate direct-push <c>X-Command-Id</c> with a fallback queued command.</param>
        /// <returns>A newly initialized <see cref="ScreenCommand"/>.</returns>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="screenId"/> or <paramref name="commandId"/> is empty, required fields are blank, or lengths exceed <see cref="DomainConstants"/> limits.</exception>
        public static ScreenCommand Create(
                Guid screenId,
                string commandType,
                string httpMethod,
                string targetPath,
                string? payloadJson,
                string? headersJson,
                int ttlSeconds,
                DateTimeOffset utcNow,
                bool isForced = false,
                Guid? commandId = null)
        {
                // Guard against orphan commands targeting an empty screen identifier or an explicitly empty command ID.
                if (screenId == Guid.Empty)
                {
                        throw new DomainValidationException(message: "ScreenId is required for a screen command.");
                }

                if (commandId == Guid.Empty)
                {
                        throw new DomainValidationException(message: "CommandId cannot be empty when explicitly provided.");
                }

                ValidateRequiredLength(value: commandType, maxLength: DomainConstants.MAX_COMMAND_TYPE_LENGTH, fieldName: nameof(commandType));
                ValidateRequiredLength(value: targetPath, maxLength: DomainConstants.MAX_TARGET_PATH_LENGTH, fieldName: nameof(targetPath));

                // Default omitted HTTP methods to POST and uppercase for consistent downstream HTTP dispatch.
                string normalizedMethod = string.IsNullOrWhiteSpace(value: httpMethod) ? "POST" : httpMethod.Trim().ToUpperInvariant();
                if (normalizedMethod.Length > DomainConstants.MAX_HTTP_METHOD_LENGTH)
                {
                        throw new DomainValidationException(message: $"HttpMethod exceeds maximum length of {DomainConstants.MAX_HTTP_METHOD_LENGTH}.");
                }

                // Fall back to the domain default TTL when callers supply 0 or negative seconds so commands never expire on creation.
                int effectiveTtl = ttlSeconds > 0 ? ttlSeconds : DomainConstants.DEFAULT_COMMAND_TTL_SECONDS;

                // Non-standard raw payload storage: PayloadJson and HeadersJson are stored verbatim without JSON parsing or schema validation.
                // Gain: Zero serialization overhead when falling back from direct HTTP forwarding to the heartbeat queue.
                // Loss: Malformed JSON payloads or headers are only detected when the target screen runtime parses the command.
                return new ScreenCommand
                {
                        CommandId = commandId ?? Guid.NewGuid(),
                        ScreenId = screenId,
                        CommandType = commandType.Trim(),
                        HttpMethod = normalizedMethod,
                        TargetPath = targetPath.Trim(),
                        PayloadJson = payloadJson,
                        HeadersJson = headersJson,
                        Status = ScreenCommandStatus.Pending,
                        IsForced = isForced,
                        CreatedAtUtc = utcNow,
                        ExpiresAtUtc = utcNow.AddSeconds(seconds: effectiveTtl)
                };
        }

        /// <summary>
        /// Transitions the command to <see cref="ScreenCommandStatus.Dispatched"/> and stamps the current dispatch lease time.
        /// </summary>
        /// <param name="utcNow">The current UTC timestamp when the command was delivered in a heartbeat response.</param>
        /// <remarks>
        /// Intentionally permits transitioning from either <see cref="ScreenCommandStatus.Pending"/> or an expired-lease
        /// <see cref="ScreenCommandStatus.Dispatched"/> state so timed-out deliveries can be re-leased without reverting to
        /// <see cref="ScreenCommandStatus.Pending"/>. Repository lease queries are responsible for excluding terminal states and expired TTLs.
        /// </remarks>
        public void MarkDispatched(DateTimeOffset utcNow)
        {
                // Updating DispatchedAtUtc on each attempt starts a fresh lease window if a previous delivery timed out.
                this.Status = ScreenCommandStatus.Dispatched;
                this.DispatchedAtUtc = utcNow;
        }

        /// <summary>
        /// Records the screen's terminal execution outcome (<see cref="ScreenCommandStatus.Acknowledged"/> or <see cref="ScreenCommandStatus.Failed"/>).
        /// </summary>
        /// <param name="succeeded"><see langword="true"/> when the screen executed the command successfully; <see langword="false"/> when execution failed.</param>
        /// <param name="resultMessage">Optional outcome or error summary reported by the screen; truncated to <see cref="DomainConstants.MAX_RESULT_MESSAGE_LENGTH"/>.</param>
        /// <param name="utcNow">The current UTC timestamp when acknowledgment arrived.</param>
        /// <remarks>
        /// Trusts the caller and repository lookup to scope the command to its owning <see cref="ScreenId"/> before invoking.
        /// </remarks>
        public void Acknowledge(bool succeeded, string? resultMessage, DateTimeOffset utcNow)
        {
                // Map outcome to terminal status and truncate long error messages rather than rejecting acknowledgment.
                this.Status = succeeded ? ScreenCommandStatus.Acknowledged : ScreenCommandStatus.Failed;
                this.ResultMessage = TruncateMessage(message: resultMessage);
                this.AcknowledgedAtUtc = utcNow;
        }

        /// <summary>
        /// Determines whether the command has reached or passed its TTL at <paramref name="utcNow"/>.
        /// </summary>
        /// <param name="utcNow">The UTC timestamp to evaluate against <see cref="ExpiresAtUtc"/>.</param>
        /// <returns><see langword="true"/> if <paramref name="utcNow"/> is greater than or equal to <see cref="ExpiresAtUtc"/>; otherwise <see langword="false"/>.</returns>
        public bool IsExpired(DateTimeOffset utcNow)
        {
                // Inclusive (>=) boundary ensures commands exactly at their expiration instant are treated as expired.
                return utcNow >= this.ExpiresAtUtc;
        }

        /// <summary>
        /// Validates that a required command field is non-empty and within its configured persistence length ceiling.
        /// </summary>
        /// <param name="value">The raw string value to validate.</param>
        /// <param name="maxLength">The maximum permitted trimmed length.</param>
        /// <param name="fieldName">The parameter name reported in validation errors.</param>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="value"/> is blank or exceeds <paramref name="maxLength"/>.</exception>
        private static void ValidateRequiredLength(string value, int maxLength, string fieldName)
        {
                if (string.IsNullOrWhiteSpace(value: value))
                {
                        throw new DomainValidationException(message: $"'{fieldName}' is required.");
                }

                // Measure trimmed length to match the stored value assigned in Create.
                if (value.Trim().Length > maxLength)
                {
                        throw new DomainValidationException(message: $"'{fieldName}' exceeds maximum length of {maxLength}.");
                }
        }

        /// <summary>
        /// Trims an optional acknowledgment message and truncates it to <see cref="DomainConstants.MAX_RESULT_MESSAGE_LENGTH"/>.
        /// </summary>
        /// <param name="message">The raw acknowledgment message from the screen.</param>
        /// <returns>The trimmed, bounded message, or <see langword="null"/> if null or whitespace.</returns>
        private static string? TruncateMessage(string? message)
        {
                if (string.IsNullOrWhiteSpace(value: message))
                {
                        return null;
                }

                // Clamp oversized diagnostic payloads instead of throwing so command completion always persists cleanly.
                string trimmed = message.Trim();
                return trimmed.Length <= DomainConstants.MAX_RESULT_MESSAGE_LENGTH
                        ? trimmed
                        : trimmed[..DomainConstants.MAX_RESULT_MESSAGE_LENGTH];
        }
}


using ScreenManagerService.Domain.Common;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Domain.ValueObjects;

namespace ScreenManagerService.Domain.Entities;

/// <summary>
/// Aggregate root representing a registered exhibition screen, its hardware specs, authentication credential digest,
/// administrative approval state, and heartbeat-driven presence and readiness state.
/// </summary>
/// <remarks>
/// Non-standard dual state machine &amp; readiness model: Separates slow administrative trust (<see cref="RegistrationStatus"/>: <see cref="ScreenRegistrationStatus.Pending"/> → <see cref="ScreenRegistrationStatus.Approved"/> ↔ <see cref="ScreenRegistrationStatus.Revoked"/>) from volatile heartbeat liveness (<see cref="PresenceStatus"/>: <see cref="ScreenPresenceStatus.Offline"/> ↔ <see cref="ScreenPresenceStatus.Online"/>) and active visitor-session readiness (<see cref="CanAcceptChanges"/>).
/// <para>What we gain (Pros): Network drops or kiosk reboots never invalidate administrative approval, revoking a screen immediately blocks authentication and forces presence <see cref="ScreenPresenceStatus.Offline"/>, and non-forced UI/game updates automatically defer while a child is playing. What we lose (Cons): Dispatch and authorization paths must evaluate multiple orthogonal flags (<see cref="RegistrationStatus"/>, <see cref="ResolveEffectivePresence"/>, and <see cref="CanAcceptChanges"/>) rather than a single status enum.</para>
/// <para>Non-standard heartbeat mutation bypass: High-frequency heartbeat ingestion and atomic offline sweeps update <see cref="PresenceStatus"/>, <see cref="LastHeartbeatUtc"/>, <see cref="PublicIpAddress"/>, <see cref="LocalIpAddress"/>, <see cref="ReachableBaseUrl"/>, <see cref="Specs"/>, <see cref="CanAcceptChanges"/>, and <see cref="ReadinessUpdatedAtUtc"/> directly via set-based SQL in <c>ScreenRepository</c> rather than loading this aggregate into EF Core change tracking (which is why no <c>RecordHeartbeat</c> method exists here).</para>
/// <para>What we gain (Pros): Eliminates aggregate load round-trips and change-tracker allocations on frequent heartbeat pulses. What we lose (Cons): Repository SQL updates must manually mirror the aggregate's approval gating and timestamp invariants.</para>
/// </remarks>
public sealed class Screen
{
        /// <summary>
        /// Initializes an empty <see cref="Screen"/> instance for EF Core materialization.
        /// </summary>
        private Screen()
        {
                // Kept private so application code must construct valid screens through CreatePending.
        }

        /// <summary>Gets the unique surrogate identifier of the screen.</summary>
        public Guid ScreenId { get; private set; }

        /// <summary>Gets the unique logical node identifier reported by the screen at enrollment.</summary>
        public string NodeId { get; private set; } = string.Empty;

        /// <summary>Gets the normalized uppercase colon-delimited MAC address (<c>AA:BB:CC:DD:EE:FF</c>) used for physical device correlation, or <see langword="null"/> if unreported.</summary>
        /// <remarks>
        /// Non-standard value-object persistence: Validates incoming values with <see cref="ValueObjects.MacAddress.Parse"/> while storing the canonical <see cref="string"/> directly on the entity instead of exposing a <see cref="ValueObjects.MacAddress"/> property.
        /// <para>What we gain (Pros): Straightforward EF Core filtered unique index configuration (<c>MacAddress IS NOT NULL</c>) and zero value-converter friction in LINQ queries. What we lose (Cons): Code inside the aggregate must funnel all MAC writes through <see cref="NormalizeOptionalMac"/> rather than relying on compile-time type safety.</para>
        /// </remarks>
        public string? MacAddress { get; private set; }

        /// <summary>Gets the optional human-readable display name assigned to the screen.</summary>
        public string? Name { get; private set; }

        /// <summary>Gets the optional physical exhibition room or zone location description.</summary>
        public string? Location { get; private set; }

        /// <summary>Gets the 64-character SHA-256 hex digest of the screen's bearer secret.</summary>
        /// <remarks>
        /// Non-standard secret hashing: Stores an unsalted SHA-256 hex digest rather than bcrypt/Argon2 or plaintext tokens.
        /// <para>What we gain (Pros): Sub-millisecond bearer token verification on high-frequency heartbeat endpoints while still protecting the database against credential disclosure. What we lose (Cons): Requires secrets to be high-entropy machine-generated tokens (never user-chosen passwords) because SHA-256 is fast to brute-force on low-entropy inputs.</para>
        /// </remarks>
        public string SecretHash { get; private set; } = string.Empty;

        /// <summary>Gets the administrative trust and approval status (<c>Pending</c>, <c>Approved</c>, or <c>Revoked</c>).</summary>
        public ScreenRegistrationStatus RegistrationStatus { get; private set; }

        /// <summary>Gets the last persisted presence status updated by heartbeats and background timeout sweeps.</summary>
        /// <remarks>
        /// Use <see cref="ResolveEffectivePresence"/> when exact real-time liveness is required, because the persisted value can lag behind <see cref="LastHeartbeatUtc"/> between background monitor sweeps.
        /// </remarks>
        public ScreenPresenceStatus PresenceStatus { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the screen is currently idle/ready to accept disruptive changes
        /// (such as UI updates, game switches, or reloads) without interrupting an active child session.
        /// </summary>
        /// <remarks>
        /// Non-standard readiness gating: Tracks visitor-session busy state directly on the aggregate so the server defers non-forced updates rather than pushing UI reloads unconditionally.
        /// <para>What we gain (Pros): Children at exhibition kiosks are never kicked out mid-game by background content publishes. What we lose (Cons): Defaults to <see langword="true"/> for backward compatibility with legacy clients and relies on screens pulsing <see langword="false"/>/<see langword="true"/> honestly via heartbeats.</para>
        /// </remarks>
        public bool CanAcceptChanges { get; private set; } = true;

        /// <summary>Gets the UTC timestamp when the screen last reported its <see cref="CanAcceptChanges"/> readiness state.</summary>
        public DateTimeOffset? ReadinessUpdatedAtUtc { get; private set; }

        /// <summary>Gets the most recent external IP observed from the reverse proxy or socket.</summary>
        public string? PublicIpAddress { get; private set; }

        /// <summary>Gets the most recent LAN IP reported by the screen.</summary>
        public string? LocalIpAddress { get; private set; }

        /// <summary>Gets the screen's directly reachable HTTP(S) base URL when on LAN or VPN, or <see langword="null"/> for queue-only off-LAN screens.</summary>
        public string? ReachableBaseUrl { get; private set; }

        /// <summary>Gets the screen's hardware, display, and runtime specifications.</summary>
        public ScreenSpecs Specs { get; private set; } = new ScreenSpecs(
                resolutionWidth: null,
                resolutionHeight: null,
                orientation: null,
                osInfo: null,
                appVersion: null,
                metadataJson: null);

        /// <summary>Gets the UTC timestamp of the most recent accepted heartbeat, or <see langword="null"/> if never pinged.</summary>
        public DateTimeOffset? LastHeartbeatUtc { get; private set; }

        /// <summary>Gets the UTC timestamp when the screen first enrolled.</summary>
        public DateTimeOffset CreatedAtUtc { get; private set; }

        /// <summary>Gets the UTC timestamp when the screen record was last modified.</summary>
        public DateTimeOffset UpdatedAtUtc { get; private set; }

        /// <summary>Gets the UTC timestamp when an administrator last approved the screen, or <see langword="null"/> if never approved.</summary>
        public DateTimeOffset? ApprovedAtUtc { get; private set; }

        /// <summary>Gets the UTC timestamp when an administrator revoked the screen, or <see langword="null"/> when active or pending.</summary>
        public DateTimeOffset? RevokedAtUtc { get; private set; }

        /// <summary>
        /// Creates a new <see cref="Screen"/> in the <see cref="ScreenRegistrationStatus.Pending"/> and <see cref="ScreenPresenceStatus.Offline"/> state.
        /// </summary>
        /// <param name="screenId">Requested unique screen identifier; if <see cref="Guid.Empty"/>, a new GUID is generated.</param>
        /// <param name="nodeId">Required logical node identifier reported by the screen.</param>
        /// <param name="macAddress">Optional physical MAC address in any supported format; normalized to <c>AA:BB:CC:DD:EE:FF</c>.</param>
        /// <param name="name">Optional human-readable display name.</param>
        /// <param name="location">Optional physical exhibition location.</param>
        /// <param name="localIpAddress">Optional LAN IP address reported by the device.</param>
        /// <param name="reachableBaseUrl">Optional directly reachable HTTP(S) base URL for LAN forwarding.</param>
        /// <param name="specs">Optional validated <see cref="ScreenSpecs"/>; defaults to an empty specs instance when <see langword="null"/>.</param>
        /// <param name="secretHash">Required 64-character SHA-256 hex digest of the screen's initial bearer secret.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <returns>A newly initialized <see cref="Screen"/> awaiting administrator approval.</returns>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="nodeId"/>, <paramref name="secretHash"/>, <paramref name="macAddress"/>, or any optional field length is invalid.</exception>
        public static Screen CreatePending(
                Guid screenId,
                string nodeId,
                string? macAddress,
                string? name,
                string? location,
                string? localIpAddress,
                string? reachableBaseUrl,
                ScreenSpecs? specs,
                string secretHash,
                DateTimeOffset utcNow)
        {
                // Enforce required identity and credential invariants before normalizing optional fields.
                ValidateRequiredNodeId(nodeId: nodeId);
                ValidateSecretHash(secretHash: secretHash);
                string? normalizedMac = NormalizeOptionalMac(macAddress: macAddress);

                return new Screen
                {
                        // Generate a fresh surrogate key when callers omit ScreenId so persistence always receives a non-empty PK.
                        ScreenId = screenId == Guid.Empty ? Guid.NewGuid() : screenId,
                        // Persist the trimmed NodeId to match normalized uniqueness lookups in ScreenRepository.
                        NodeId = nodeId.Trim(),
                        MacAddress = normalizedMac,
                        Name = NormalizeOptional(value: name, maxLength: DomainConstants.MAX_NAME_LENGTH, fieldName: nameof(name)),
                        Location = NormalizeOptional(value: location, maxLength: DomainConstants.MAX_LOCATION_LENGTH, fieldName: nameof(location)),
                        LocalIpAddress = NormalizeOptional(value: localIpAddress, maxLength: DomainConstants.MAX_IP_ADDRESS_LENGTH, fieldName: nameof(localIpAddress)),
                        ReachableBaseUrl = NormalizeOptional(value: reachableBaseUrl, maxLength: DomainConstants.MAX_BASE_URL_LENGTH, fieldName: nameof(reachableBaseUrl)),
                        Specs = specs ?? new ScreenSpecs(resolutionWidth: null, resolutionHeight: null, orientation: null, osInfo: null, appVersion: null, metadataJson: null),
                        SecretHash = secretHash,
                        // New devices always enter Pending/Offline until an administrator explicitly grants trust.
                        RegistrationStatus = ScreenRegistrationStatus.Pending,
                        PresenceStatus = ScreenPresenceStatus.Offline,
                        // Screens default to accepting changes until they explicitly pulse busy during a child session.
                        CanAcceptChanges = true,
                        CreatedAtUtc = utcNow,
                        UpdatedAtUtc = utcNow
                };
        }

        /// <summary>
        /// Updates metadata, network coordinates, and specs when an unapproved screen retries enrollment while still <see cref="ScreenRegistrationStatus.Pending"/>.
        /// </summary>
        /// <param name="macAddress">Optional updated MAC address; preserves existing value when blank or <see langword="null"/>.</param>
        /// <param name="name">Optional updated display name; preserves existing value when <see langword="null"/>.</param>
        /// <param name="location">Optional updated exhibition location; preserves existing value when <see langword="null"/>.</param>
        /// <param name="localIpAddress">Optional updated LAN IP address; preserves existing value when blank or <see langword="null"/>.</param>
        /// <param name="reachableBaseUrl">Optional updated reachable base URL; preserves existing value when <see langword="null"/>.</param>
        /// <param name="specs">Optional updated <see cref="ScreenSpecs"/>; preserves existing specs when <see langword="null"/>.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <remarks>
        /// Intentionally acts as a no-op once the screen is <see cref="ScreenRegistrationStatus.Approved"/> or <see cref="ScreenRegistrationStatus.Revoked"/> so unauthenticated enrollment retries cannot mutate trusted or revoked screen records.
        /// </remarks>
        /// <exception cref="DomainValidationException">Thrown when a provided MAC address or string field violates validation rules.</exception>
        public void UpdatePendingEnrollment(
                string? macAddress,
                string? name,
                string? location,
                string? localIpAddress,
                string? reachableBaseUrl,
                ScreenSpecs? specs,
                DateTimeOffset utcNow)
        {
                // Ignore enrollment retries once an admin has acted on the screen to prevent unauthenticated metadata tampering.
                if (this.RegistrationStatus != ScreenRegistrationStatus.Pending)
                {
                        return;
                }

                // Coalesce omitted fields with existing values so partial retry payloads do not erase prior enrollment data.
                // NodeId is intentionally immutable after creation because it serves as the stable enrollment correlation key.
                this.MacAddress = NormalizeOptionalMac(macAddress: macAddress) ?? this.MacAddress;
                this.UpdateMetadata(
                        name: name ?? this.Name,
                        location: location ?? this.Location,
                        reachableBaseUrl: reachableBaseUrl ?? this.ReachableBaseUrl,
                        specs: specs ?? this.Specs,
                        utcNow: utcNow);

                // Normalize LocalIpAddress separately from admin-editable metadata so blank retry values retain the last reported LAN IP.
                this.LocalIpAddress = NormalizeOptional(value: localIpAddress, maxLength: DomainConstants.MAX_IP_ADDRESS_LENGTH, fieldName: nameof(localIpAddress)) ?? this.LocalIpAddress;
        }

        /// <summary>
        /// Transitions the screen to <see cref="ScreenRegistrationStatus.Approved"/>, enabling authentication, heartbeats, asset streaming, and command delivery.
        /// </summary>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <remarks>
        /// Can transition from either <see cref="ScreenRegistrationStatus.Pending"/> or <see cref="ScreenRegistrationStatus.Revoked"/> (re-approval), clearing <see cref="RevokedAtUtc"/>.
        /// Leaves <see cref="PresenceStatus"/> untouched (<see cref="ScreenPresenceStatus.Offline"/>) because trust approval does not imply active network connectivity until a heartbeat arrives.
        /// </remarks>
        public void Approve(DateTimeOffset utcNow)
        {
                // Clear any previous revocation timestamp so audit fields reflect the current active approval state.
                // PresenceStatus stays Offline until the screen checks in via an authenticated heartbeat.
                this.RegistrationStatus = ScreenRegistrationStatus.Approved;
                this.ApprovedAtUtc = utcNow;
                this.RevokedAtUtc = null;
                this.UpdatedAtUtc = utcNow;
        }

        /// <summary>
        /// Transitions the screen to <see cref="ScreenRegistrationStatus.Revoked"/> and immediately forces <see cref="PresenceStatus"/> to <see cref="ScreenPresenceStatus.Offline"/>.
        /// </summary>
        /// <param name="utcNow">The current UTC timestamp.</param>
        public void Revoke(DateTimeOffset utcNow)
        {
                // Drop PresenceStatus to Offline immediately so operators and queries never treat a revoked screen as online.
                // ApprovedAtUtc is intentionally retained for audit history while RevokedAtUtc records when trust was withdrawn.
                this.RegistrationStatus = ScreenRegistrationStatus.Revoked;
                this.PresenceStatus = ScreenPresenceStatus.Offline;
                this.RevokedAtUtc = utcNow;
                this.UpdatedAtUtc = utcNow;
        }

        /// <summary>
        /// Replaces the stored SHA-256 secret hash with a newly rotated digest.
        /// </summary>
        /// <param name="newSecretHash">The 64-character SHA-256 hex digest of the replacement secret.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="newSecretHash"/> is not a 64-character digest.</exception>
        public void RotateSecret(string newSecretHash, DateTimeOffset utcNow)
        {
                // Validate the new digest length before overwriting SecretHash.
                // RegistrationStatus is intentionally preserved so rotating a key never implicitly approves or revokes a screen.
                ValidateSecretHash(secretHash: newSecretHash);
                this.SecretHash = newSecretHash;
                this.UpdatedAtUtc = utcNow;
        }

        /// <summary>
        /// Updates editable administrative metadata and hardware/runtime specifications.
        /// </summary>
        /// <param name="name">Optional new display name; whitespace-only values normalize to <see langword="null"/>.</param>
        /// <param name="location">Optional new exhibition location; whitespace-only values normalize to <see langword="null"/>.</param>
        /// <param name="reachableBaseUrl">Optional new reachable LAN/VPN URL; whitespace-only values normalize to <see langword="null"/>.</param>
        /// <param name="specs">Optional replacement <see cref="ScreenSpecs"/>; existing specs are kept when <see langword="null"/>.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <exception cref="DomainValidationException">Thrown when any provided field exceeds its configured maximum length.</exception>
        public void UpdateMetadata(
                string? name,
                string? location,
                string? reachableBaseUrl,
                ScreenSpecs? specs,
                DateTimeOffset utcNow)
        {
                // Normalize optional strings to null when blank so empty form edits clear fields cleanly.
                this.Name = NormalizeOptional(value: name, maxLength: DomainConstants.MAX_NAME_LENGTH, fieldName: nameof(name));
                this.Location = NormalizeOptional(value: location, maxLength: DomainConstants.MAX_LOCATION_LENGTH, fieldName: nameof(location));
                this.ReachableBaseUrl = NormalizeOptional(value: reachableBaseUrl, maxLength: DomainConstants.MAX_BASE_URL_LENGTH, fieldName: nameof(reachableBaseUrl));
                if (specs is not null)
                {
                        // Preserve existing Specs when callers omit the specs object during metadata-only updates.
                        this.Specs = specs;
                }

                this.UpdatedAtUtc = utcNow;
        }

        /// <summary>
        /// Updates whether the screen can currently accept potentially disruptive changes without interrupting a visitor.
        /// </summary>
        /// <param name="canAcceptChanges"><see langword="true"/> if the screen is idle/ready; <see langword="false"/> if a child is mid-session.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        public void UpdateReadiness(bool canAcceptChanges, DateTimeOffset utcNow)
        {
                // Always stamp ReadinessUpdatedAtUtc even when the boolean didn't flip so operators can verify pulse freshness.
                // Setting CanAcceptChanges=false defers non-forced commands while still allowing ScreenCommand.IsForced=true overrides.
                this.CanAcceptChanges = canAcceptChanges;
                this.ReadinessUpdatedAtUtc = utcNow;
                this.UpdatedAtUtc = utcNow;
        }

        /// <summary>
        /// Calculates the screen's real-time effective presence status from <see cref="RegistrationStatus"/>,
        /// <see cref="LastHeartbeatUtc"/>, and the configured heartbeat timeout window.
        /// </summary>
        /// <param name="utcNow">The current UTC timestamp used to measure heartbeat age.</param>
        /// <param name="heartbeatTimeout">Maximum elapsed time after <see cref="LastHeartbeatUtc"/> before a screen is considered offline.</param>
        /// <returns><see cref="ScreenPresenceStatus.Online"/> if approved and recently pinged; otherwise <see cref="ScreenPresenceStatus.Offline"/>.</returns>
        /// <remarks>
        /// Complements the persisted <see cref="PresenceStatus"/> column so read models never show stale <see cref="ScreenPresenceStatus.Online"/> status while waiting for the next background offline sweep.
        /// <para>What we gain (Pros): Read queries always reflect exact real-time liveness without tightening background sweep intervals. What we lose (Cons): Callers must pass a consistent clock and timeout, and the persisted <see cref="PresenceStatus"/> column may briefly lag until the next worker sweep.</para>
        /// </remarks>
        public ScreenPresenceStatus ResolveEffectivePresence(DateTimeOffset utcNow, TimeSpan heartbeatTimeout)
        {
                // Only approved screens with at least one recorded heartbeat can ever evaluate as Online.
                if (this.RegistrationStatus != ScreenRegistrationStatus.Approved || !this.LastHeartbeatUtc.HasValue)
                {
                        return ScreenPresenceStatus.Offline;
                }

                // Boundary is inclusive (<=) so a heartbeat exactly at the timeout threshold still counts as Online.
                TimeSpan elapsed = utcNow - this.LastHeartbeatUtc.Value;
                return elapsed <= heartbeatTimeout ? ScreenPresenceStatus.Online : ScreenPresenceStatus.Offline;
        }

        /// <summary>
        /// Validates that a screen node identifier is non-empty and within <see cref="DomainConstants.MAX_NODE_ID_LENGTH"/>.
        /// </summary>
        /// <param name="nodeId">The node identifier to validate.</param>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="nodeId"/> is blank or exceeds the maximum length.</exception>
        private static void ValidateRequiredNodeId(string nodeId)
        {
                if (string.IsNullOrWhiteSpace(value: nodeId))
                {
                        throw new DomainValidationException(message: "NodeId is required.");
                }

                // Measure trimmed length so surrounding whitespace does not skew validation against the stored value.
                if (nodeId.Trim().Length > DomainConstants.MAX_NODE_ID_LENGTH)
                {
                        throw new DomainValidationException(message: $"NodeId exceeds maximum length of {DomainConstants.MAX_NODE_ID_LENGTH}.");
                }
        }

        /// <summary>
        /// Validates that a secret hash is present and matches the exact 64-character SHA-256 hex length.
        /// </summary>
        /// <param name="secretHash">The hexadecimal secret digest string to validate.</param>
        /// <exception cref="DomainValidationException">Thrown when <paramref name="secretHash"/> is blank or not 64 characters long.</exception>
        private static void ValidateSecretHash(string secretHash)
        {
                // Enforce exact SHA-256 hex digest length to guard against unhashed secrets or truncated hashes being persisted.
                if (string.IsNullOrWhiteSpace(value: secretHash) || secretHash.Length != DomainConstants.SECRET_HASH_HEX_LENGTH)
                {
                        throw new DomainValidationException(message: "SecretHash must be a valid 64-character SHA-256 hex string.");
                }
        }

        /// <summary>
        /// Parses and normalizes an optional MAC address string, returning <see langword="null"/> when omitted or blank.
        /// </summary>
        /// <param name="macAddress">The raw optional MAC address string.</param>
        /// <returns>The canonical <c>AA:BB:CC:DD:EE:FF</c> string, or <see langword="null"/> when blank.</returns>
        /// <exception cref="DomainValidationException">Thrown when a non-blank value is not a valid 12-hex MAC address.</exception>
        private static string? NormalizeOptionalMac(string? macAddress)
        {
                // Treat blank strings identically to null so optional MAC fields do not fail validation when omitted.
                return string.IsNullOrWhiteSpace(value: macAddress)
                        ? null
                        : ValueObjects.MacAddress.Parse(rawMac: macAddress).Value;
        }

        /// <summary>
        /// Trims an optional string field, converting blank values to <see langword="null"/> and enforcing maximum length.
        /// </summary>
        /// <param name="value">The raw optional input string.</param>
        /// <param name="maxLength">The maximum permitted length after trimming.</param>
        /// <param name="fieldName">The field name reported in validation exceptions.</param>
        /// <returns>The trimmed string, or <see langword="null"/> if null or whitespace.</returns>
        /// <exception cref="DomainValidationException">Thrown when the trimmed string exceeds <paramref name="maxLength"/>.</exception>
        private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
        {
                // Collapse whitespace-only inputs to null so database columns store consistent NULLs instead of empty strings.
                if (string.IsNullOrWhiteSpace(value: value))
                {
                        return null;
                }

                string trimmed = value.Trim();
                if (trimmed.Length > maxLength)
                {
                        throw new DomainValidationException(message: $"'{fieldName}' exceeds maximum length of {maxLength}.");
                }

                return trimmed;
        }
}


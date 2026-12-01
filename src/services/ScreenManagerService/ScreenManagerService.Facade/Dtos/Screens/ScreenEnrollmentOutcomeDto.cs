namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Outcome of an idempotent screen enrollment or explicit bearer-secret rotation operation.
/// </summary>
/// <remarks>
/// Security semantics: <paramref name="Secret"/> is a one-time plaintext credential that is only populated when
/// <paramref name="IsNewRegistration"/> is <see langword="true"/> (new enrollment) or when returned by a secret-rotation
/// command. Idempotent re-enrollments and concurrent enrollment races return <see langword="null"/> for
/// <paramref name="Secret"/> so existing credentials are never re-exposed.
/// <para>
/// What we gain (Pros): Safe unauthenticated boot retries without leaking bearer secrets to replay callers.
/// What we lose (Cons): If a newly enrolled screen crashes before saving its one-time secret, an administrator must rotate it explicitly.
/// </para>
/// </remarks>
/// <param name="ScreenId">Unique server-assigned identifier of the enrolled screen.</param>
/// <param name="NodeId">Stable node identifier associated with the screen.</param>
/// <param name="RegistrationStatus">
/// Current registration status (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>).
/// Secret rotation preserves the existing status without downgrading an approved screen.
/// </param>
/// <param name="Secret">
/// One-time plaintext bearer secret (<c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> token material) on first registration or
/// secret rotation; <see langword="null"/> on idempotent re-enrollment of an existing screen.
/// </param>
/// <param name="IsNewRegistration">
/// <see langword="true"/> when a new screen record was created; <see langword="false"/> for existing-screen idempotent
/// matches, lost creation races, or secret rotations.
/// </param>
public sealed record ScreenEnrollmentOutcomeDto(
        Guid ScreenId,
        string NodeId,
        string RegistrationStatus,
        string? Secret,
        bool IsNewRegistration);


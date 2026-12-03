namespace ScreenManagerService.Application.Interfaces;

/// <summary>
/// Generates cryptographic screen secrets and performs constant-time hash verification.
/// </summary>
/// <remarks>
/// Non-standard machine-token hashing: Uses unsalted SHA-256 over CSPRNG 256-bit machine secrets with constant-time
/// byte comparison rather than slow adaptive password-hashing algorithms (such as Argon2id, BCrypt, or PBKDF2).
/// <para>
/// What we gain (Pros): Sub-millisecond token verification capable of sustaining high-frequency kiosk heartbeats and asset proxy requests without CPU exhaustion.
/// What we lose (Cons): Only safe for high-entropy machine-generated secrets; must never be reused for low-entropy human passwords.
/// </para>
/// </remarks>
public interface IScreenSecretHasher
{
        /// <summary>
        /// Generates a cryptographically random, URL-safe 256-bit plaintext secret.
        /// </summary>
        /// <returns>A URL-safe base64-encoded random secret string without padding.</returns>
        public string GenerateSecret();

        /// <summary>
        /// Computes a 64-character lowercase SHA-256 hex digest of <paramref name="plaintextSecret"/>.
        /// </summary>
        /// <param name="plaintextSecret">The plaintext secret to hash.</param>
        /// <returns>The lowercase hexadecimal SHA-256 digest.</returns>
        public string HashSecret(string plaintextSecret);

        /// <summary>
        /// Verifies a plaintext secret against a stored SHA-256 hex hash in constant time to resist timing side-channels.
        /// </summary>
        /// <param name="plaintextSecret">The candidate plaintext secret presented by a caller.</param>
        /// <param name="storedSecretHash">The stored 64-character SHA-256 hex digest (or dummy hash).</param>
        /// <returns><see langword="true"/> if the computed hash matches <paramref name="storedSecretHash"/>; otherwise <see langword="false"/>.</returns>
        public bool VerifySecret(string plaintextSecret, string storedSecretHash);
}


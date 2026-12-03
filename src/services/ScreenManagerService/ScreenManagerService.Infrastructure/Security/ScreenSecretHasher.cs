using System.Security.Cryptography;
using System.Text;
using ScreenManagerService.Application.Interfaces;

namespace ScreenManagerService.Infrastructure.Security;

/// <summary>
/// Generates 256-bit CSPRNG screen bearer secrets and verifies SHA-256 hex digests in constant time.
/// </summary>
/// <remarks>
/// Non-standard credential hashing: Uses unsalted SHA-256 hex digests paired with
/// <see cref="CryptographicOperations.FixedTimeEquals(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/> instead of PBKDF2, Argon2, or BCrypt.
/// <para>
/// What we gain (Pros): Microsecond token verification on high-frequency screen heartbeats and asset-proxy requests
/// without CPU saturation, while remaining cryptographically sound because secrets are 256-bit machine-generated
/// CSPRNG tokens rather than low-entropy human passwords.
/// What we lose (Cons): Unsalted SHA-256 must never be reused for user-chosen passwords, as it offers no work-factor
/// resistance against offline brute-forcing of low-entropy inputs.
/// </para>
/// </remarks>
public sealed class ScreenSecretHasher : IScreenSecretHasher
{
        /// <summary>Byte length (256 bits) of generated cryptographic screen secrets.</summary>
        private const int SECRET_BYTE_LENGTH = 32;

        /// <summary>
        /// Generates a 256-bit cryptographically random, unpadded base64url screen bearer secret.
        /// </summary>
        /// <remarks>
        /// Uses URL-safe base64 characters (<c>-</c> and <c>_</c>) with trailing <c>=</c> padding stripped so secrets
        /// can be embedded cleanly in JSON, environment configs, and HTTP headers without percent-encoding.
        /// </remarks>
        /// <returns>A 43-character URL-safe random plaintext secret.</returns>
        public string GenerateSecret()
        {
                // Draw 256 bits from the OS CSPRNG so brute-forcing or colliding tokens is computationally infeasible.
                byte[] randomBytes = RandomNumberGenerator.GetBytes(count: SECRET_BYTE_LENGTH);

                // Convert to unpadded base64url (RFC 4648 §5) for safe transport in headers and configuration files.
                return Convert.ToBase64String(inArray: randomBytes)
                        .Replace(oldValue: "+", newValue: "-", comparisonType: StringComparison.Ordinal)
                        .Replace(oldValue: "/", newValue: "_", comparisonType: StringComparison.Ordinal)
                        .TrimEnd(trimChar: '=');
        }

        /// <summary>
        /// Computes the lowercase SHA-256 hexadecimal digest of <paramref name="plaintextSecret"/>.
        /// </summary>
        /// <param name="plaintextSecret">The plaintext screen bearer secret to hash.</param>
        /// <returns>A 64-character lowercase hexadecimal SHA-256 digest matching <c>DomainConstants.SECRET_HASH_HEX_LENGTH</c>.</returns>
        public string HashSecret(string plaintextSecret)
        {
                byte[] inputBytes = Encoding.UTF8.GetBytes(s: plaintextSecret);
                byte[] digest = SHA256.HashData(source: inputBytes);

                // Lowercase hex matches DomainConstants.SECRET_HASH_HEX_LENGTH (64 chars) stored in Screens.SecretHash.
                return Convert.ToHexStringLower(inArray: digest);
        }

        /// <summary>
        /// Verifies <paramref name="plaintextSecret"/> against <paramref name="storedSecretHash"/> using a
        /// constant-time byte comparison.
        /// </summary>
        /// <remarks>
        /// Normalizes comparison via UTF-8 bytes of the 64-char hex strings and guards equal length before calling
        /// <see cref="CryptographicOperations.FixedTimeEquals(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/> to avoid timing side channels.
        /// </remarks>
        /// <param name="plaintextSecret">The incoming bearer secret presented by the screen.</param>
        /// <param name="storedSecretHash">The persisted lowercase SHA-256 hex digest from <c>Screens.SecretHash</c>.</param>
        /// <returns><see langword="true"/> if the computed digest matches <paramref name="storedSecretHash"/>; otherwise <see langword="false"/>.</returns>
        public bool VerifySecret(string plaintextSecret, string storedSecretHash)
        {
                // Reject blank inputs early without revealing anything about valid secret length or hash format.
                if (string.IsNullOrWhiteSpace(value: plaintextSecret) || string.IsNullOrWhiteSpace(value: storedSecretHash))
                {
                        return false;
                }

                string computedHash = this.HashSecret(plaintextSecret: plaintextSecret);

                // Compare UTF-8 bytes of the lowercase hex digests directly (assumes storedSecretHash is lowercase, matching HashSecret)
                // so FixedTimeEquals checks every byte without string.Equals short-circuiting on the first mismatch.
                byte[] computedBytes = Encoding.UTF8.GetBytes(s: computedHash);
                byte[] storedBytes = Encoding.UTF8.GetBytes(s: storedSecretHash);

                // FixedTimeEquals requires equal-length spans and prevents byte-by-byte timing leakage.
                return computedBytes.Length == storedBytes.Length
                        && CryptographicOperations.FixedTimeEquals(left: computedBytes, right: storedBytes);
        }
}


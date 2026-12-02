using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Validates <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> bearer tokens in constant time.
/// </summary>
/// <remarks>
/// Non-standard internal token validation flow: Instead of issuing stateless JWTs or calling an external OAuth introspection server,
/// sibling services (gated behind <c>InternalApiKeyFilter</c> on <c>/auth/validate</c>) submit opaque <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c>
/// tokens here for live database + constant-time SHA-256 verification against <see cref="ScreenRegistrationStatus.Approved"/>.
/// <para>
/// What we gain (Pros): Instantaneous revocation (no stale JWT expiry window), zero symmetric/asymmetric signing-key distribution across exhibition kiosks, and protection against timing-based screen ID enumeration via <see cref="DUMMY_HASH"/> verification on misses.
/// What we lose (Cons): Requires an internal HTTP hop and SQL lookup per uncached token validation in sibling services.
/// </para>
/// </remarks>
public sealed class ValidateScreenTokenCommandHandler : IValidateScreenTokenCommandHandler
{
        /// <summary>Required prefix identifying ScreenManagerService-issued screen bearer tokens.</summary>
        private const string TOKEN_PREFIX = "scr_";

        /// <summary>
        /// Fixed 64-character fallback hash passed to <see cref="IScreenSecretHasher.VerifySecret"/> when no screen
        /// matches the parsed ID, keeping verification timing uniform across found and missing screens.
        /// </summary>
        private static readonly string DUMMY_HASH = new string(c: '0', count: 64);

        /// <summary>Repository used to fetch the screen record and its stored SHA-256 secret hash.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Constant-time SHA-256 secret verifier.</summary>
        private readonly IScreenSecretHasher _secretHasher;

        /// <summary>
        /// Initializes a new instance of <see cref="ValidateScreenTokenCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository used to look up screens by parsed ID.</param>
        /// <param name="secretHasher">Constant-time secret hash verifier.</param>
        public ValidateScreenTokenCommandHandler(IScreenRepository screenRepository, IScreenSecretHasher secretHasher)
        {
                this._screenRepository = screenRepository;
                this._secretHasher = secretHasher;
        }

        /// <summary>
        /// Parses and validates a screen bearer token, returning identity and validity metadata without throwing on invalid credentials.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Parse the token via <see cref="TryParseToken"/> (accepting optional <c>Bearer </c> prefix and <c>scr_&lt;guid&gt;.&lt;secret&gt;</c> format).
        /// 2. Load the screen by <c>screenId</c>; substitute <see cref="DUMMY_HASH"/> when null so constant-time hashing still executes.
        /// 3. Verify both that the secret hash matches and that <see cref="Screen.RegistrationStatus"/> is <see cref="ScreenRegistrationStatus.Approved"/>.
        /// 4. Return a non-throwing <see cref="ScreenTokenValidationDto"/> (<c>IsValid = false</c> on mismatch or non-approved status, while preserving screen context when the screen exists so internal callers can distinguish pending/revoked screens if desired).
        /// </remarks>
        /// <param name="command">The validation request containing the raw token or <c>Authorization</c> header value.</param>
        /// <param name="cancellationToken">A token to cancel the database lookup.</param>
        /// <returns>A <see cref="ScreenTokenValidationDto"/> indicating whether the token is currently active and approved.</returns>
        public async Task<ScreenTokenValidationDto> HandleAsync(
                ValidateScreenTokenRequest command,
                CancellationToken cancellationToken = default)
        {
                // Reject syntactically malformed tokens early before touching the database.
                if (!TryParseToken(rawToken: command.Token, screenId: out Guid screenId, secret: out string secret))
                {
                        return InvalidResult();
                }

                // Look up the target screen; if absent, verify against a dummy 64-char hash so response timing does not leak ScreenId existence.
                Screen? screen = await this._screenRepository.FindByIdAsync(screenId: screenId, cancellationToken: cancellationToken);
                string targetHash = screen?.SecretHash ?? DUMMY_HASH;

                // Always execute constant-time verification to avoid timing-based screen enumeration.
                bool secretMatches = this._secretHasher.VerifySecret(plaintextSecret: secret, storedSecretHash: targetHash);

                // Require both cryptographic match AND active Approved status so Pending or Revoked screens fail immediately.
                // Trade-off: Because /auth/validate is strictly internal-only (gated by InternalApiKeyFilter), returning ScreenId/NodeId/RegistrationStatus
                // when IsValid=false helps sibling services log why a known kiosk was rejected, while DUMMY_HASH still protects timing uniformity.
                if (screen is null || !secretMatches || screen.RegistrationStatus != ScreenRegistrationStatus.Approved)
                {
                        return new ScreenTokenValidationDto(
                                IsValid: false,
                                ScreenId: screen?.ScreenId,
                                NodeId: screen?.NodeId,
                                RegistrationStatus: screen?.RegistrationStatus.ToString());
                }

                return new ScreenTokenValidationDto(
                        IsValid: true,
                        ScreenId: screen.ScreenId,
                        NodeId: screen.NodeId,
                        RegistrationStatus: screen.RegistrationStatus.ToString());
        }

        /// <summary>
        /// Parses a raw token (optionally prefixed with <c>Bearer </c>) into its <paramref name="screenId"/> and
        /// plaintext <paramref name="secret"/> components according to <c>scr_&lt;Guid&gt;.&lt;Secret&gt;</c>.
        /// </summary>
        /// <param name="rawToken">The raw token string submitted by the caller.</param>
        /// <param name="screenId">When this method returns <see langword="true"/>, contains the non-empty parsed screen <see cref="Guid"/>.</param>
        /// <param name="secret">When this method returns <see langword="true"/>, contains the non-empty secret segment.</param>
        /// <returns><see langword="true"/> if the token matches the expected structure; otherwise <see langword="false"/>.</returns>
        private static bool TryParseToken(string? rawToken, out Guid screenId, out string secret)
        {
                screenId = Guid.Empty;
                secret = string.Empty;

                if (string.IsNullOrWhiteSpace(value: rawToken))
                {
                        return false;
                }

                // Tolerate callers forwarding a full Authorization header ("Bearer scr_...") as well as bare tokens.
                string trimmed = rawToken.Trim();
                if (trimmed.StartsWith(value: "Bearer ", comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        trimmed = trimmed["Bearer ".Length..].Trim();
                }

                // Token prefix is case-sensitive ("scr_") to match issued credentials cleanly.
                if (!trimmed.StartsWith(value: TOKEN_PREFIX, comparisonType: StringComparison.Ordinal))
                {
                        return false;
                }

                // Split on the separator dot and ensure both the GUID segment and secret segment are non-empty.
                string payload = trimmed[TOKEN_PREFIX.Length..];
                int dotIndex = payload.IndexOf(value: '.', comparisonType: StringComparison.Ordinal);
                if (dotIndex <= 0 || dotIndex == payload.Length - 1)
                {
                        return false;
                }

                string idPart = payload[..dotIndex];
                secret = payload[(dotIndex + 1)..];

                // Disallow Guid.Empty even though it parses as a valid Guid format.
                return Guid.TryParse(input: idPart, result: out screenId) && screenId != Guid.Empty;
        }

        /// <summary>
        /// Creates an unauthenticated <see cref="ScreenTokenValidationDto"/> with all screen fields cleared for malformed tokens.
        /// </summary>
        /// <returns>An invalid <see cref="ScreenTokenValidationDto"/>.</returns>
        private static ScreenTokenValidationDto InvalidResult()
        {
                return new ScreenTokenValidationDto(IsValid: false, ScreenId: null, NodeId: null, RegistrationStatus: null);
        }
}


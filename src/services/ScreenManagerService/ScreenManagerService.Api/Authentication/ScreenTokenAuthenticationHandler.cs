using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;

namespace ScreenManagerService.Api.Authentication;

/// <summary>
/// Authenticates approved exhibition screens presenting opaque <c>Bearer scr_&lt;screenId&gt;.&lt;secret&gt;</c> tokens.
/// </summary>
/// <remarks>
/// Non-standard authentication scheme: Uses database-backed opaque <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> bearer tokens
/// instead of stateless JWTs, loading the <see cref="Screen"/> from SQL Server, checking <c>Approved</c> status,
/// and verifying the stored secret hash on every request.
/// <para>What we gain (Pros): Instant per-request revocation and secret rotation without token blacklists or short JWT expiry headaches on unattended kiosk devices. What we lose (Cons): Adds a database read and hash verification on every authenticated screen request, unlike self-contained JWT validation.</para>
/// </remarks>
public sealed class ScreenTokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
        /// <summary>
        /// Authentication scheme name registered for opaque screen bearer tokens.
        /// </summary>
        public const string SCHEME_NAME = "ScreenToken";

        /// <summary>
        /// Literal token prefix (<c>scr_</c>) distinguishing screen bearer tokens from JWTs.
        /// </summary>
        public const string TOKEN_PREFIX = "scr_";

        /// <summary>
        /// Repository used to load the target <see cref="Screen"/> record and check its registration status.
        /// </summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>
        /// Hasher used to verify the plaintext secret portion against the stored SHA-256 hash.
        /// </summary>
        private readonly IScreenSecretHasher _secretHasher;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenTokenAuthenticationHandler"/>.
        /// </summary>
        /// <param name="options">Monitored authentication scheme options.</param>
        /// <param name="logger">Factory for diagnostic loggers.</param>
        /// <param name="encoder">URL encoder required by <see cref="AuthenticationHandler{TOptions}"/>.</param>
        /// <param name="screenRepository">Repository for resolving screen records by identifier.</param>
        /// <param name="secretHasher">Constant-time secret verifier for screen tokens.</param>
        public ScreenTokenAuthenticationHandler(
                IOptionsMonitor<AuthenticationSchemeOptions> options,
                ILoggerFactory logger,
                UrlEncoder encoder,
                IScreenRepository screenRepository,
                IScreenSecretHasher secretHasher)
                : base(options: options, logger: logger, encoder: encoder)
        {
                this._screenRepository = screenRepository;
                this._secretHasher = secretHasher;
        }

        /// <summary>
        /// Validates the incoming <c>Bearer scr_&lt;screenId&gt;.&lt;secret&gt;</c> credential against the persisted screen record.
        /// </summary>
        /// <returns>
        /// <see cref="AuthenticateResult.NoResult()"/> if no syntactically valid <c>scr_</c> bearer token is present;
        /// <see cref="AuthenticateResult.Fail(string)"/> if the screen does not exist, is not approved, or the secret fails verification;
        /// otherwise <see cref="AuthenticateResult.Success(AuthenticationTicket)"/> with <c>NameIdentifier</c>, <c>Name</c>, and <c>Screen</c> role claims.
        /// </returns>
        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
                // Return NoResult (rather than Fail) when the header is missing or not a well-formed scr_ token so
                // anonymous endpoints (/enroll, /health) and fallback challenge behavior remain unaffected.
                if (!this.TryExtractToken(screenId: out Guid screenId, rawSecret: out string rawSecret))
                {
                        return AuthenticateResult.NoResult();
                }

                // Look up the screen on every request so revocations and pending approvals take effect immediately.
                // Any non-Approved state (Pending or Revoked) fails authentication explicitly.
                Screen? screen = await this._screenRepository.FindByIdAsync(
                        screenId: screenId,
                        cancellationToken: this.Context.RequestAborted);

                if (screen is null || screen.RegistrationStatus != ScreenRegistrationStatus.Approved)
                {
                        return AuthenticateResult.Fail(failureMessage: "Screen is not registered or not approved.");
                }

                // Verify the presented plaintext secret against the stored hash before minting claims.
                if (!this._secretHasher.VerifySecret(plaintextSecret: rawSecret, storedSecretHash: screen.SecretHash))
                {
                        return AuthenticateResult.Fail(failureMessage: "Invalid screen token.");
                }

                // Bind NameIdentifier to ScreenId so downstream endpoints can enforce route-id == claim-id ownership.
                Claim[] claims =
                [
                        new Claim(type: ClaimTypes.NameIdentifier, value: screen.ScreenId.ToString(format: "D")),
                        new Claim(type: ClaimTypes.Name, value: screen.NodeId),
                        new Claim(type: ClaimTypes.Role, value: "Screen")
                ];

                ClaimsIdentity identity = new ClaimsIdentity(claims: claims, authenticationType: SCHEME_NAME);
                ClaimsPrincipal principal = new ClaimsPrincipal(identity: identity);
                AuthenticationTicket ticket = new AuthenticationTicket(principal: principal, authenticationScheme: SCHEME_NAME);

                return AuthenticateResult.Success(ticket: ticket);
        }

        /// <summary>
        /// Parses the <c>Authorization: Bearer scr_&lt;screenId&gt;.&lt;secret&gt;</c> header into its GUID and secret components.
        /// </summary>
        /// <param name="screenId">When this method returns <see langword="true"/>, contains the non-empty parsed screen GUID.</param>
        /// <param name="rawSecret">When this method returns <see langword="true"/>, contains the non-empty secret segment.</param>
        /// <returns><see langword="true"/> if the header contains a well-formed <c>scr_</c> bearer token; otherwise, <see langword="false"/>.</returns>
        private bool TryExtractToken(out Guid screenId, out string rawSecret)
        {
                screenId = Guid.Empty;
                rawSecret = string.Empty;

                // Reject non-Bearer schemes early.
                string authorization = this.Request.Headers.Authorization.ToString();
                if (!authorization.StartsWith(value: "Bearer ", comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        return false;
                }

                // Require the exact lowercase "scr_" prefix after trimming whitespace around the token.
                string token = authorization["Bearer ".Length..].Trim();
                if (!token.StartsWith(value: TOKEN_PREFIX, comparisonType: StringComparison.Ordinal))
                {
                        return false;
                }

                // Split "<screenId>.<secret>" on the first dot; reject missing (-1), leading (0), or trailing dots so neither part is empty.
                string payload = token[TOKEN_PREFIX.Length..];
                int dotIndex = payload.IndexOf(value: '.', comparisonType: StringComparison.Ordinal);
                if (dotIndex <= 0 || dotIndex == payload.Length - 1)
                {
                        return false;
                }

                // Reject Guid.Empty even though it parses as a valid GUID format.
                string idPart = payload[..dotIndex];
                rawSecret = payload[(dotIndex + 1)..];
                return Guid.TryParse(input: idPart, result: out screenId) && screenId != Guid.Empty;
        }
}


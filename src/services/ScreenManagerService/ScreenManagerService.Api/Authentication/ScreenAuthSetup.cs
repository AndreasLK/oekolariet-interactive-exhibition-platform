using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using ScreenManagerService.Api.Common;

namespace ScreenManagerService.Api.Authentication;

/// <summary>
/// Configures dual JWT + opaque <see cref="ScreenTokenAuthenticationHandler"/> authentication, authorization policies,
/// and per-IP fixed-window rate limiting for anonymous screen enrollment.
/// </summary>
/// <remarks>
/// Non-standard authentication dispatch: Registers a policy scheme (<see cref="POLICY_SCHEME_NAME"/>) as the default
/// authentication scheme that inspects the incoming <c>Authorization</c> header prefix to route <c>Bearer scr_*</c>
/// tokens to <see cref="ScreenTokenAuthenticationHandler"/> and all other bearer tokens to standard
/// <see cref="JwtBearerDefaults.AuthenticationScheme"/>.
/// <para>
/// Token lifecycle: Kiosks enroll anonymously (<c>POST /api/v1/screens/enroll</c>) and receive a one-time
/// <c>scr_&lt;screenId&gt;.&lt;secret&gt;</c> token while <c>Pending</c>, which is rejected until an administrator
/// approves the screen. Even when <see cref="ApiConstants.ALLOW_ANONYMOUS_ADMIN_ACCESS_KEY"/> opens
/// <see cref="POLICY_ADMIN"/> for testing, <see cref="POLICY_SCREEN_ONLY"/> stays enforced so screen endpoints can
/// still read <c>ClaimTypes.NameIdentifier</c> to verify screen ownership.
/// </para>
/// <para>What we gain (Pros): Admin UI/service callers use standard JWTs (or passwordless test access) while kiosk screens use DB-backed revocable <c>scr_</c> tokens on the same API host. What we lose (Cons): Adds header-prefix routing indirection and couples screen endpoints to a custom scheme selector.</para>
/// </remarks>
public static class ScreenAuthSetup
{
        /// <summary>
        /// Default authentication policy scheme name that routes <c>Bearer scr_*</c> requests to
        /// <see cref="ScreenTokenAuthenticationHandler"/> and all other bearer requests to JWT Bearer authentication.
        /// </summary>
        public const string POLICY_SCHEME_NAME = "ScreenManagerBearerSelector";

        /// <summary>
        /// Authorization policy name required by administrative screen management endpoints.
        /// </summary>
        public const string POLICY_ADMIN = ScreenAuthPolicies.POLICY_ADMIN;

        /// <summary>
        /// Authorization policy name required by screen listing, UI publishing, and command-status endpoints.
        /// </summary>
        public const string POLICY_PUBLISH = ScreenAuthPolicies.POLICY_PUBLISH;

        /// <summary>
        /// Authorization policy name restricting screen-facing endpoints (heartbeat, command ack, asset streaming)
        /// exclusively to the <see cref="ScreenTokenAuthenticationHandler.SCHEME_NAME"/> scheme and <c>Screen</c> role.
        /// </summary>
        public const string POLICY_SCREEN_ONLY = ScreenAuthPolicies.POLICY_SCREEN_ONLY;

        /// <summary>
        /// Rate-limiter policy name applied to anonymous <c>POST /api/v1/screens/enroll</c> requests.
        /// </summary>
        public const string ENROLL_RATE_LIMIT_POLICY = "ScreenEnrollRateLimit";

        /// <summary>
        /// Maximum number of anonymous enrollment requests permitted per client IP within each 1-minute fixed window.
        /// </summary>
        private const int ENROLL_PERMIT_LIMIT = 15;

        /// <summary>
        /// Minimum HMAC-SHA256 signing key length in bytes.
        /// </summary>
        private const int MIN_SIGNING_KEY_BYTES = 32;

        /// <summary>
        /// Registers the dual authentication schemes, authorization policies, and enrollment rate limiter in DI.
        /// </summary>
        /// <param name="services">The service collection to configure.</param>
        /// <param name="configuration">Application configuration supplying <c>Jwt:SigningKey</c>, <c>Jwt:Issuer</c>, and <c>Jwt:Audience</c>.</param>
        /// <returns>The updated <see cref="IServiceCollection"/> for chaining.</returns>
        public static IServiceCollection AddScreenManagerAuth(this IServiceCollection services, IConfiguration configuration)
        {
                bool allowAnonymousAdmin = configuration.GetValue<bool>(key: ApiConstants.ALLOW_ANONYMOUS_ADMIN_ACCESS_KEY);

                // Register a policy scheme as the default so ASP.NET Core selects the authentication handler dynamically per request.
                services.AddAuthentication(defaultScheme: POLICY_SCHEME_NAME)
                        .AddPolicyScheme(authenticationScheme: POLICY_SCHEME_NAME, displayName: "JWT or ScreenToken", configureOptions: options =>
                        {
                                options.ForwardDefaultSelector = context =>
                                {
                                        // Inspect the Authorization header prefix; only "Bearer scr_..." routes to ScreenTokenAuthenticationHandler.
                                        // Missing headers or standard JWTs fall back to JwtBearer, which returns NoResult() on anonymous routes.
                                        // Note: Routing uses case-insensitive matching, while ScreenTokenAuthenticationHandler enforces lowercase "scr_".
                                        string auth = context.Request.Headers.Authorization.ToString();
                                        return auth.StartsWith(value: $"Bearer {ScreenTokenAuthenticationHandler.TOKEN_PREFIX}", comparisonType: StringComparison.OrdinalIgnoreCase)
                                                ? ScreenTokenAuthenticationHandler.SCHEME_NAME
                                                : JwtBearerDefaults.AuthenticationScheme;
                                };
                        })
                        .AddJwtBearer(configureOptions: options => ConfigureJwtBearer(
                                options: options,
                                configuration: configuration,
                                allowMissingSigningKey: allowAnonymousAdmin))
                        .AddScheme<AuthenticationSchemeOptions, ScreenTokenAuthenticationHandler>(
                                authenticationScheme: ScreenTokenAuthenticationHandler.SCHEME_NAME,
                                configureOptions: _ => { });

                // Define separated policies: admin and publish policies pin to JwtBearer (unless open test mode is enabled),
                // whereas screen endpoints pin explicitly to ScreenToken so even a forged JWT Role="Screen" claim is rejected.
                services.AddAuthorizationBuilder()
                        .AddPolicy(name: POLICY_ADMIN, configurePolicy: policy => ConfigureUserPolicy(
                                policy: policy,
                                allowAnonymousAdmin: allowAnonymousAdmin,
                                predicate: ScreenAuthPolicies.IsAdmin))
                        .AddPolicy(name: POLICY_PUBLISH, configurePolicy: policy => ConfigureUserPolicy(
                                policy: policy,
                                allowAnonymousAdmin: allowAnonymousAdmin,
                                predicate: ScreenAuthPolicies.CanPublish))
                        .AddPolicy(name: POLICY_SCREEN_ONLY, configurePolicy: policy =>
                                policy.AddAuthenticationSchemes(ScreenTokenAuthenticationHandler.SCHEME_NAME)
                                        .RequireAuthenticatedUser()
                                        .RequireRole(ScreenAuthPolicies.ROLE_SCREEN));

                // Protect anonymous screen enrollment from flooding by throttling per resolved remote IP (429 with zero queueing).
                // Pros: Immediate 429 shedding prevents connection exhaustion during kiosk boot storms or abuse.
                // Cons: Callers whose RemoteIpAddress is unavailable (e.g., TestServer) share a single "unknown" partition bucket.
                services.AddRateLimiter(configureOptions: options =>
                {
                        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                        options.AddPolicy(policyName: ENROLL_RATE_LIMIT_POLICY, partitioner: httpContext =>
                                RateLimitPartition.GetFixedWindowLimiter(
                                        partitionKey: ClientIpResolver.ResolveRemoteIp(httpContext: httpContext) ?? "unknown",
                                        factory: _ => new FixedWindowRateLimiterOptions
                                        {
                                                PermitLimit = ENROLL_PERMIT_LIMIT,
                                                Window = TimeSpan.FromMinutes(minutes: 1),
                                                QueueLimit = 0
                                        }));
                });

                return services;
        }

        /// <summary>
        /// Configures symmetric HMAC JWT bearer validation parameters from <c>Jwt:*</c> configuration keys.
        /// </summary>
        /// <param name="options">The <see cref="JwtBearerOptions"/> instance to populate.</param>
        /// <param name="configuration">Application configuration supplying Base64-encoded <c>Jwt:SigningKey</c>, <c>Jwt:Issuer</c>, and <c>Jwt:Audience</c>.</param>
        /// <param name="allowMissingSigningKey">Whether to skip signing-key enforcement when open anonymous test mode is active.</param>
        private static void ConfigureJwtBearer(JwtBearerOptions options, IConfiguration configuration, bool allowMissingSigningKey)
        {
                string? signingKey = configuration["Jwt:SigningKey"];
                string? issuer = configuration["Jwt:Issuer"];
                string? audience = configuration["Jwt:Audience"];

                // In open test mode without a configured signing key, allow startup without crashing on Jwt:SigningKey.
                if (string.IsNullOrWhiteSpace(value: signingKey))
                {
                        if (allowMissingSigningKey)
                        {
                                return;
                        }

                        throw new InvalidOperationException(message: "Jwt:SigningKey must be configured.");
                }

                byte[] signingKeyBytes = Convert.FromBase64String(s: signingKey);
                if (signingKeyBytes.Length < MIN_SIGNING_KEY_BYTES)
                {
                        throw new InvalidOperationException(message: $"Jwt:SigningKey must decode to at least {MIN_SIGNING_KEY_BYTES} bytes.");
                }

                // Preserve AuthService claim names ("role", "name", "permission") without Microsoft WS-Federation remapping.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(key: signingKeyBytes),
                        ValidateIssuer = !string.IsNullOrWhiteSpace(value: issuer),
                        ValidIssuer = issuer,
                        ValidateAudience = !string.IsNullOrWhiteSpace(value: audience),
                        ValidAudience = audience,
                        ValidateLifetime = true,
                        RequireSignedTokens = true,
                        RequireExpirationTime = true,
                        NameClaimType = ScreenAuthPolicies.NAME_CLAIM_TYPE,
                        RoleClaimType = ScreenAuthPolicies.ROLE_CLAIM_TYPE
                };
        }

        /// <summary>
        /// Configures a JWT-authenticated user policy with optional open anonymous test-mode bypass.
        /// </summary>
        /// <param name="policy">The authorization policy builder to configure.</param>
        /// <param name="allowAnonymousAdmin">Whether anonymous test access is enabled via configuration.</param>
        /// <param name="predicate">Principal predicate evaluated for authenticated JWT callers.</param>
        private static void ConfigureUserPolicy(
                Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder policy,
                bool allowAnonymousAdmin,
                Func<ClaimsPrincipal, bool> predicate)
        {
                if (allowAnonymousAdmin)
                {
                        // Open test mode: permit user-facing requests without requiring an AuthService JWT.
                        policy.RequireAssertion(handler: _ => true);
                        return;
                }

                // Pin explicitly to JwtBearer so opaque scr_* screen tokens can never satisfy user policies.
                policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                        .RequireAuthenticatedUser()
                        .RequireAssertion(handler: context => predicate(arg: context.User));
        }
}


using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using EditorService.Application.Authorization;

namespace EditorService.Api.Authentication;

// Validates AuthService JWTs and maps effective permissions
// to Editor endpoint authorization policies.
public static class EditorAuthSetup
{
        public const string POLICY_CREATE_GAME = EditorPermissionNames.CREATE_GAME;
        public const string POLICY_EDIT_DRAFT = "EditDraft";
        public const string POLICY_ACQUIRE_LOCK = "AcquireGameLock";
        public const string POLICY_RENEW_LOCK = "RenewGameLock";
        public const string POLICY_RELEASE_LOCK = "ReleaseGameLock";
        public const string POLICY_PUBLISH_GAME = EditorPermissionNames.PUBLISH_GAME;
        public const string POLICY_DELETE_GAME = EditorPermissionNames.DELETE_GAME;

        private const int MIN_SIGNING_KEY_BYTES = 32;


        public static IServiceCollection AddEditorAuthentication(
                this IServiceCollection services,
                IConfiguration configuration)
        {
                // Fail fast when the shared JWT configuration is missing.
                IConfigurationSection jwt =
                        configuration.GetRequiredSection(key: "Jwt");

                string issuer = jwt["Issuer"]
                        ?? throw new InvalidOperationException(
                                message: "JWT issuer is missing.");

                string audience = jwt["Audience"]
                        ?? throw new InvalidOperationException(
                                message: "JWT audience is missing.");

                string signingKey = jwt["SigningKey"]
                        ?? throw new InvalidOperationException(
                                message: "JWT signing key is missing.");

                byte[] signingKeyBytes =
                        Convert.FromBase64String(s: signingKey);

                // Reject invalid or insufficient signing configurations.
                if (signingKeyBytes.Length < MIN_SIGNING_KEY_BYTES
                        || string.IsNullOrWhiteSpace(issuer)
                        || string.IsNullOrWhiteSpace(audience))
                {
                        throw new InvalidOperationException(
                                message: "Invalid JWT configuration.");
                }

                services
                        .AddAuthentication(
                                defaultScheme: JwtBearerDefaults.AuthenticationScheme)
                        .AddJwtBearer(options =>
                        {
                                // Preserve the AuthService claim contract.
                                options.MapInboundClaims = false;

                                // Validate token origin, audience, signature and lifetime.
                                options.TokenValidationParameters = new()
                                {
                                        ValidateIssuer = true,
                                        ValidIssuer = issuer,

                                        ValidateAudience = true,
                                        ValidAudience = audience,

                                        ValidateIssuerSigningKey = true,
                                        IssuerSigningKey = new SymmetricSecurityKey(
                                                key: signingKeyBytes),

                                        ValidAlgorithms =
                                                [SecurityAlgorithms.HmacSha256],

                                        ValidateLifetime = true,
                                        RequireExpirationTime = true,
                                        RequireSignedTokens = true,
                                        ClockSkew = TimeSpan.Zero,

                                        NameClaimType = "name",
                                        RoleClaimType = "role"
                                };

                                options.Events = new JwtBearerEvents
                                {
                                        OnTokenValidated = context =>
                                        {
                                                // Require a stable account identity.
                                                string[] subjects = context.Principal?
                                                        .FindAll("sub")
                                                        .Select(claim => claim.Value)
                                                        .ToArray() ?? [];

                                                if (subjects.Length != 1
                                                        || !Guid.TryParse(subjects[0], out Guid id)
                                                        || id == Guid.Empty)
                                                {
                                                        context.Fail(
                                                                failureMessage: "Invalid account identity.");
                                                }

                                                return Task.CompletedTask;
                                        }
                                };
                        });

                RegisterPolicies(services);

                return services;
        }


        private static void RegisterPolicies(
                IServiceCollection services)
        {
                // Authorize effective permissions, not role names.
                // Resource-specific ownership is checked separately.
                services.AddAuthorizationBuilder()

                        .AddPolicy(
                                name: POLICY_CREATE_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.CREATE_GAME))

                        .AddPolicy(
                                name: POLICY_EDIT_DRAFT,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.EDIT_OWN_DRAFT,
                                                EditorPermissionNames.EDIT_ANY_DRAFT))

                        // Editing, publishing and deletion all require an edit lock.
                        .AddPolicy(
                                name: POLICY_ACQUIRE_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.EDIT_OWN_DRAFT,
                                                EditorPermissionNames.EDIT_ANY_DRAFT,
                                                EditorPermissionNames.PUBLISH_GAME,
                                                EditorPermissionNames.DELETE_GAME))

                        .AddPolicy(
                                name: POLICY_RENEW_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.EDIT_OWN_DRAFT,
                                                EditorPermissionNames.EDIT_ANY_DRAFT,
                                                EditorPermissionNames.PUBLISH_GAME,
                                                EditorPermissionNames.DELETE_GAME))

                        // Allow users to release their own locks after permission removal.
                        // Lock ownership is enforced by resource authorization.
                        .AddPolicy(
                                name: POLICY_RELEASE_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser())

                        .AddPolicy(
                                name: POLICY_PUBLISH_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.PUBLISH_GAME))

                        .AddPolicy(
                                name: POLICY_DELETE_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                EditorPermissionNames.CLAIM_TYPE,
                                                EditorPermissionNames.DELETE_GAME));
        }
}

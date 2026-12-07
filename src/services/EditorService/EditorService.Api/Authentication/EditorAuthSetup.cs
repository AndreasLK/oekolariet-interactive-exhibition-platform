using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace EditorService.Api.Authentication;

public static class EditorAuthSetup
{
        public const string POLICY_CREATE_GAME = "CreateGame";
        public const string POLICY_EDIT_DRAFT = "EditDraft";
        public const string POLICY_ACQUIRE_LOCK = "AcquireGameLock";
        public const string POLICY_RENEW_LOCK = "RenewGameLock";
        public const string POLICY_RELEASE_LOCK = "ReleaseGameLock";

        public const string POLICY_PUBLISH_GAME = "PublishGame";
        public const string POLICY_DELETE_GAME = "DeleteGame";

        private const string PERMISSION_CLAIM = "permission";
        private const int MIN_SIGNING_KEY_BYTES = 32;


        public static IServiceCollection AddEditorAuthentication(
                this IServiceCollection services,
                IConfiguration configuration)
        {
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
                services.AddAuthorizationBuilder()

                        .AddPolicy(
                                name: POLICY_CREATE_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                PERMISSION_CLAIM,
                                                "CreateGame"))

                        .AddPolicy(
                                name: POLICY_EDIT_DRAFT,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                PERMISSION_CLAIM,
                                                "EditOwnDraft",
                                                "EditAnyDraft"))

                        .AddPolicy(
                                name: POLICY_ACQUIRE_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                PERMISSION_CLAIM,
                                                "EditOwnDraft",
                                                "EditAnyDraft",
                                                "PublishGame",
                                                "DeleteGame"))

                        .AddPolicy(
                                name: POLICY_RENEW_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                PERMISSION_CLAIM,
                                                "EditOwnDraft",
                                                "EditAnyDraft",
                                                "PublishGame",
                                                "DeleteGame"))

                        .AddPolicy(
                                name: POLICY_RELEASE_LOCK,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser())


                        .AddPolicy(
                                name: POLICY_PUBLISH_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                PERMISSION_CLAIM,
                                                "PublishGame"))

                        .AddPolicy(
                                name: POLICY_DELETE_GAME,
                                configurePolicy: policy => policy
                                        .RequireAuthenticatedUser()
                                        .RequireClaim(
                                                PERMISSION_CLAIM,
                                                "DeleteGame"));
        }
}

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.AspNetCore;

// Shared server-side validation of AuthService access tokens.
public static class DependencyInjection
{
        private const int MIN_SIGNING_KEY_BYTES = 32;


        public static IServiceCollection AddAuthServiceJwtBearer(
                this IServiceCollection services,
                IConfiguration configuration)
        {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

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

                // Fail fast when the security configuration is invalid.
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
                                options.MapInboundClaims = false;

                                // Validate the shared AuthService token contract.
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
                                        OnTokenValidated = ValidateSubjectAsync
                                };
                        });

                return services;
        }


        private static Task ValidateSubjectAsync(
                TokenValidatedContext context)
        {
                // Require exactly one stable account identity.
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
}

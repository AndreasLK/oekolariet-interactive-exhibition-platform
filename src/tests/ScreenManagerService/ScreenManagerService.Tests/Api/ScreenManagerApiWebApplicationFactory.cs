using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using ScreenManagerService.Tests.TestDoubles;

namespace ScreenManagerService.Tests.Api;

/// <summary>
/// <see cref="WebApplicationFactory{TEntryPoint}"/> for <c>ScreenManagerService.Api</c> integration tests.
/// </summary>
public sealed class ScreenManagerApiWebApplicationFactory : WebApplicationFactory<ScreenManagerApiMarker>
{
        /// <summary>Base64-encoded symmetric signing key configured for test Admin JWTs.</summary>
        public const string TEST_JWT_KEY = "dGVzdC1zaWduaW5nLWtleS1hdC1sZWFzdC0zMi1ieXRlcy1sb25nIQ==";

        /// <summary>Internal API key configured for <c>/auth/validate</c> tests.</summary>
        public const string TEST_INTERNAL_API_KEY = "test-internal-api-key";

        /// <summary>
        /// SQL Server Testcontainers connection string injected into the test host.
        /// </summary>
        private readonly string _connectionString;

        /// <summary>
        /// Optional sub-path prefix (e.g., <c>/screen-manager</c>) passed to <c>UsePathBase</c>.
        /// </summary>
        private readonly string? _pathBase;

        /// <summary>
        /// Controls whether <c>Auth:AllowAnonymousAdminAccess</c> is enabled for the test host instance.
        /// </summary>
        private readonly bool _allowAnonymousAdminAccess;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenManagerApiWebApplicationFactory"/>.
        /// </summary>
        /// <param name="connectionString">SQL Server connection string for the isolated test database.</param>
        /// <param name="pathBase">Optional URL <c>PathBase</c> prefix for reverse-proxy routing tests.</param>
        /// <param name="allowAnonymousAdminAccess">
        /// Whether to enable passwordless admin test mode; defaults to <see langword="false"/> so strict JWT tests remain isolated.
        /// </param>
        public ScreenManagerApiWebApplicationFactory(
                string connectionString,
                string? pathBase = null,
                bool allowAnonymousAdminAccess = false)
        {
                this._connectionString = connectionString;
                this._pathBase = pathBase;
                this._allowAnonymousAdminAccess = allowAnonymousAdminAccess;
                this.TimeProvider = new FixedTimeProvider();
        }

        /// <summary>Gets the deterministic test clock.</summary>
        public FixedTimeProvider TimeProvider { get; }

        /// <summary>Creates a signed Admin JWT accepted by <c>ScreenManagerAdmin</c> policy.</summary>
        public static string CreateAdminJwt()
        {
                SymmetricSecurityKey key = new SymmetricSecurityKey(key: Convert.FromBase64String(s: TEST_JWT_KEY));
                SigningCredentials creds = new SigningCredentials(key: key, algorithm: SecurityAlgorithms.HmacSha256);

                JwtSecurityToken token = new JwtSecurityToken(
                        issuer: "Oekolariet.Test",
                        audience: "Oekolariet.Platform",
                        claims: [new Claim(type: ClaimTypes.Role, value: "Admin"), new Claim(type: ClaimTypes.Name, value: "admin-user")],
                        expires: DateTime.UtcNow.AddHours(value: 1),
                        signingCredentials: creds);

                return new JwtSecurityTokenHandler().WriteToken(token: token);
        }

        /// <inheritdoc/>
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
                builder.UseEnvironment(environment: "Development");
                builder.ConfigureAppConfiguration(configureDelegate: (_, config) =>
                {
                        Dictionary<string, string?> values = new Dictionary<string, string?>
                        {
                                ["ConnectionStrings:ScreenManagerDatabase"] = this._connectionString,
                                ["Database:AutoMigrate"] = "false",
                                ["Jwt:SigningKey"] = TEST_JWT_KEY,
                                ["Jwt:Issuer"] = "Oekolariet.Test",
                                ["Jwt:Audience"] = "Oekolariet.Platform",
                                ["ScreenManager:InternalApiKey"] = TEST_INTERNAL_API_KEY,
                                // Override appsettings.Development.json open defaults so strict auth/CORS tests stay isolated unless opted in.
                                ["Auth:AllowAnonymousAdminAccess"] = this._allowAnonymousAdminAccess ? "true" : "false",
                                ["Cors:AllowAnyOrigin"] = "false",
                                ["PathBase"] = this._pathBase
                        };
                        config.AddInMemoryCollection(initialData: values);
                });

                builder.ConfigureServices(configureServices: services =>
                {
                        services.RemoveAll<TimeProvider>();
                        services.AddSingleton<TimeProvider>(implementationInstance: this.TimeProvider);
                });
        }
}


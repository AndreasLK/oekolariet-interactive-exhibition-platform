using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace HighscoreService.Hub.Api.Authentication
{
        /// <summary>
        /// Authenticates internal server-to-server callers using the <c>X-Internal-Api-Key</c> header.
        /// </summary>
        /// <remarks>
        /// WHY: Gives <c>EditorService</c> a dedicated service-account credential for game statistics and
        /// cascading game-deletion calls without requiring a human <c>HubAdmin</c> JWT, using fixed-time comparison.
        /// </remarks>
        public sealed class InternalApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
        {
                /// <summary>
                /// Authentication scheme name for internal service API keys.
                /// </summary>
                public const string SCHEME_NAME = "InternalApiKey";

                /// <summary>
                /// HTTP request header carrying the shared service API key.
                /// </summary>
                public const string HEADER_NAME = "X-Internal-Api-Key";

                /// <summary>
                /// Role claim assigned to authenticated internal service callers.
                /// </summary>
                public const string INTERNAL_SERVICE_ROLE = "InternalService";

                private readonly IOptionsMonitor<InternalServiceAuthOptions> _serviceAuthOptions;

                /// <summary>
                /// Initializes a new instance of the <see cref="InternalApiKeyAuthenticationHandler"/> class.
                /// </summary>
                public InternalApiKeyAuthenticationHandler(
                        IOptionsMonitor<AuthenticationSchemeOptions> options,
                        ILoggerFactory logger,
                        UrlEncoder encoder,
                        IOptionsMonitor<InternalServiceAuthOptions> serviceAuthOptions)
                        : base(options: options, logger: logger, encoder: encoder)
                {
                        this._serviceAuthOptions = serviceAuthOptions;
                }

                /// <inheritdoc />
                protected override Task<AuthenticateResult> HandleAuthenticateAsync()
                {
                        if (!this.Request.Headers.TryGetValue(key: HEADER_NAME, value: out Microsoft.Extensions.Primitives.StringValues headerValues))
                        {
                                return Task.FromResult(result: AuthenticateResult.NoResult());
                        }

                        string? suppliedKey = headerValues.FirstOrDefault();
                        string? configuredKey = this._serviceAuthOptions.CurrentValue.EditorServiceApiKey;
                        if (string.IsNullOrWhiteSpace(value: configuredKey))
                        {
                                return Task.FromResult(result: AuthenticateResult.Fail(failureMessage: "Internal service API key is not configured."));
                        }

                        if (string.IsNullOrEmpty(value: suppliedKey) || !ConstantTimeEquals(expected: configuredKey, actual: suppliedKey))
                        {
                                return Task.FromResult(result: AuthenticateResult.Fail(failureMessage: "Invalid internal service API key."));
                        }

                        Claim[] claims =
                        [
                                new Claim(type: ClaimTypes.Name, value: "EditorService"),
                                new Claim(type: "role", value: INTERNAL_SERVICE_ROLE),
                                new Claim(type: ClaimTypes.Role, value: INTERNAL_SERVICE_ROLE)
                        ];

                        ClaimsIdentity identity = new(claims: claims, authenticationType: SCHEME_NAME);
                        ClaimsPrincipal principal = new(identity: identity);
                        AuthenticationTicket ticket = new(principal: principal, authenticationScheme: SCHEME_NAME);
                        return Task.FromResult(result: AuthenticateResult.Success(ticket: ticket));
                }

                private static bool ConstantTimeEquals(string expected, string actual)
                {
                        byte[] expectedBytes = Encoding.UTF8.GetBytes(s: expected);
                        byte[] actualBytes = Encoding.UTF8.GetBytes(s: actual);
                        return expectedBytes.Length == actualBytes.Length
                                && CryptographicOperations.FixedTimeEquals(left: expectedBytes, right: actualBytes);
                }
        }
}


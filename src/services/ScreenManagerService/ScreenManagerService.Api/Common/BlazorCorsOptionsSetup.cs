using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace ScreenManagerService.Api.Common;

/// <summary>
/// Configures the fail-closed CORS policy (<see cref="ApiConstants.CORS_POLICY_NAME"/>) for Blazor WebAssembly clients.
/// </summary>
/// <remarks>
/// Non-standard CORS policy configuration: Fails closed when <c>Cors:AllowedOrigins</c> is empty or missing by
/// registering the policy without calling <c>WithOrigins</c> or <c>AllowAnyOrigin</c>, rather than falling back to
/// wildcard origins in Development.
/// <para>What we gain (Pros): Eliminates accidental wildcard CORS exposure in misconfigured deployments while keeping normalizes/deduplicated origin matching and exposing <c>Location</c>, <c>Content-Disposition</c>, and <c>Content-Length</c> to Blazor WASM. What we lose (Cons): Browser clients are blocked until at least one origin is explicitly configured in <c>Cors:AllowedOrigins</c>.</para>
/// </remarks>
internal sealed class BlazorCorsOptionsSetup : IConfigureOptions<CorsOptions>
{
        /// <summary>
        /// Configuration source supplying the <c>Cors:AllowedOrigins</c> string array.
        /// </summary>
        private readonly IConfiguration _configuration;

        /// <summary>
        /// Initializes a new instance of <see cref="BlazorCorsOptionsSetup"/>.
        /// </summary>
        /// <param name="configuration">Application configuration containing <see cref="ApiConstants.CORS_ALLOWED_ORIGINS_KEY"/>.</param>
        public BlazorCorsOptionsSetup(IConfiguration configuration)
        {
                this._configuration = configuration;
        }

        /// <summary>
        /// Populates <see cref="CorsOptions"/> with the normalized allowed origins, allowed HTTP verbs, and exposed headers
        /// required by Blazor WebAssembly clients.
        /// </summary>
        /// <param name="options">The <see cref="CorsOptions"/> instance being configured.</param>
        public void Configure(CorsOptions options)
        {
                // Normalize configured origins (trim whitespace and trailing slashes) so exact origin matching never fails on formatting differences.
                string[] origins = this._configuration
                        .GetSection(key: ApiConstants.CORS_ALLOWED_ORIGINS_KEY)
                        .Get<string[]>()?
                        .Where(predicate: origin => !string.IsNullOrWhiteSpace(value: origin))
                        .Select(selector: origin => origin.Trim().TrimEnd(trimChar: '/'))
                        .Distinct(comparer: StringComparer.OrdinalIgnoreCase)
                        .ToArray() ?? [];

                options.AddPolicy(name: ApiConstants.CORS_POLICY_NAME, configurePolicy: policy =>
                {
                        // Only whitelist origins when explicitly configured; leaving origins empty makes the policy fail closed.
                        if (origins.Length > 0)
                        {
                                policy.WithOrigins(origins: origins);
                        }

                        // Expose Location (201/202 polling URLs) and content metadata headers so Blazor WASM HttpClient can inspect them.
                        // Intentionally omit AllowCredentials() because auth uses explicit Authorization: Bearer headers, avoiding cookie CSRF.
                        policy.AllowAnyHeader()
                                .WithMethods("GET", "POST", "PATCH", "PUT", "DELETE", "OPTIONS")
                                .WithExposedHeaders(HeaderNames.Location, HeaderNames.ContentDisposition, HeaderNames.ContentLength);
                });
        }
}


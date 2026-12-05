using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace ScreenManagerService.Api.Common;

/// <summary>
/// Configures the fail-closed CORS policy (<see cref="ApiConstants.CORS_POLICY_NAME"/>) for Blazor WebAssembly clients.
/// </summary>
/// <remarks>
/// Non-standard CORS policy configuration: Fails closed when <c>Cors:AllowedOrigins</c> is empty unless
/// <see cref="ApiConstants.CORS_ALLOW_ANY_ORIGIN_KEY"/> is <see langword="true"/> (or <c>"*"</c> is listed), in
/// which case any origin is permitted so standalone <c>ScreenManagerService.Web</c> test instances work from any port.
/// <c>AllowCredentials()</c> is intentionally omitted (auth uses explicit <c>Authorization: Bearer</c> headers, not
/// cookies), which prevents cookie CSRF and keeps <c>AllowAnyOrigin()</c> valid in ASP.NET Core.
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
                bool allowAnyOrigin = this._configuration.GetValue<bool>(key: ApiConstants.CORS_ALLOW_ANY_ORIGIN_KEY);

                // Normalize configured origins (trim whitespace and trailing slashes) so exact origin matching never fails on formatting differences.
                string[] origins = this._configuration
                        .GetSection(key: ApiConstants.CORS_ALLOWED_ORIGINS_KEY)
                        .Get<string[]>()?
                        .Where(predicate: origin => !string.IsNullOrWhiteSpace(value: origin))
                        .Select(selector: origin => origin.Trim().TrimEnd(trimChar: '/'))
                        .Distinct(comparer: StringComparer.OrdinalIgnoreCase)
                        .ToArray() ?? [];

                bool hasWildcardOrigin = origins.Contains(value: "*", comparer: StringComparer.Ordinal);

                options.AddPolicy(name: ApiConstants.CORS_POLICY_NAME, configurePolicy: policy =>
                {
                        // Allow any origin when open test mode is enabled; otherwise require explicit origins so production fails closed.
                        if (allowAnyOrigin || hasWildcardOrigin)
                        {
                                policy.AllowAnyOrigin();
                        }
                        else if (origins.Length > 0)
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


using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using ScreenManagerService.Api.Common;

namespace ScreenManagerService.Api.Extensions;

/// <summary>
/// Configures reverse-proxy forwarded headers, optional <c>PathBase</c> sub-path mounting, and fail-closed Blazor CORS.
/// </summary>
/// <remarks>
/// Non-standard reverse-proxy configuration: Clears <see cref="ForwardedHeadersOptions.KnownProxies"/> and
/// <see cref="ForwardedHeadersOptions.KnownIPNetworks"/> with <see cref="ForwardedHeadersOptions.ForwardLimit"/> set to
/// <see langword="null"/>, trusting <c>X-Forwarded-*</c> headers from any upstream hop.
/// <para>What we gain (Pros): Works seamlessly behind dynamic container/reverse-proxy IPs (Docker Compose, Traefik, Nginx) without hardcoding proxy subnets, and preserves real client IPs for rate limiting and heartbeats. What we lose (Cons): Must not be exposed directly to untrusted public traffic without an edge proxy that strips or overwrites spoofed <c>X-Forwarded-*</c> headers.</para>
/// </remarks>
public static class ReverseProxySetup
{
        /// <summary>
        /// Registers <see cref="ForwardedHeadersOptions"/> and <see cref="BlazorCorsOptionsSetup"/> in the DI container.
        /// </summary>
        /// <param name="services">The service collection to configure.</param>
        /// <param name="configuration">Application configuration passed for setup consistency.</param>
        /// <returns>The updated <see cref="IServiceCollection"/> for chaining.</returns>
        public static IServiceCollection AddScreenManagerReverseProxyAndCors(
                this IServiceCollection services,
                IConfiguration configuration)
        {
                // Trust all X-Forwarded-* headers across multi-hop proxies because container bridge IPs are ephemeral.
                // ForwardLimit = null processes the full X-Forwarded-For chain (ASP.NET Core defaults to 1 hop).
                services.Configure<ForwardedHeadersOptions>(configureOptions: options =>
                {
                        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                                | ForwardedHeaders.XForwardedProto
                                | ForwardedHeaders.XForwardedHost
                                | ForwardedHeaders.XForwardedPrefix;
                        options.ForwardLimit = null;
                        options.KnownProxies.Clear();
                        options.KnownIPNetworks.Clear();
                });

                // Register CORS services and defer policy construction to BlazorCorsOptionsSetup so IConfiguration is read cleanly.
                services.AddCors();
                services.AddSingleton<IConfigureOptions<CorsOptions>, BlazorCorsOptionsSetup>();

                return services;
        }

        /// <summary>
        /// Registers forwarded headers, optional <c>PathBase</c> prefix stripping, and CORS middleware in the required order.
        /// </summary>
        /// <param name="app">The web application pipeline builder.</param>
        /// <param name="configuration">Application configuration supplying <see cref="ApiConstants.PATH_BASE_KEY"/>.</param>
        /// <returns>The configured <see cref="WebApplication"/> for chaining.</returns>
        public static WebApplication UseScreenManagerReverseProxyAndCors(
                this WebApplication app,
                IConfiguration configuration)
        {
                // Run UseForwardedHeaders first so HttpContext.Connection.RemoteIpAddress, Scheme, and Host are rewritten before routing or rate limiting.
                app.UseForwardedHeaders();

                // Mount under a sub-path (e.g., /screens) after UseForwardedHeaders (which may inspect X-Forwarded-Prefix)
                // and before UseCors/routing so route matching sees the stripped relative path.
                string? pathBase = NormalizePathBase(rawPathBase: configuration[ApiConstants.PATH_BASE_KEY]);
                if (!string.IsNullOrEmpty(value: pathBase))
                {
                        app.UsePathBase(pathBase: pathBase);
                }

                // Apply CORS before exception handling and auth so preflight OPTIONS requests short-circuit cleanly.
                app.UseCors(policyName: ApiConstants.CORS_POLICY_NAME);
                return app;
        }

        /// <summary>
        /// Normalizes a configured <c>PathBase</c> string to a leading-slash, no-trailing-slash path or <see langword="null"/>.
        /// </summary>
        /// <param name="rawPathBase">Raw <c>PathBase</c> value from configuration.</param>
        /// <returns>A normalized path prefix starting with <c>/</c>, or <see langword="null"/> if blank or root <c>/</c>.</returns>
        private static string? NormalizePathBase(string? rawPathBase)
        {
                if (string.IsNullOrWhiteSpace(value: rawPathBase))
                {
                        return null;
                }

                // Strip surrounding whitespace and trailing slashes; return null if only "/" remains (already at root).
                string trimmed = rawPathBase.Trim().TrimEnd(trimChar: '/');
                if (string.IsNullOrEmpty(value: trimmed))
                {
                        return null;
                }

                // Ensure UsePathBase receives a valid leading slash.
                return trimmed.StartsWith(value: "/", comparisonType: StringComparison.Ordinal)
                        ? trimmed
                        : "/" + trimmed;
        }
}


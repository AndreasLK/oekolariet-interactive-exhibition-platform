using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using ScreenManagerService.Application.Options;

namespace ScreenManagerService.Api.Common;

/// <summary>
/// Endpoint filter enforcing the configured <c>ScreenManager:InternalApiKey</c> shared secret via
/// <see cref="ApiConstants.INTERNAL_API_KEY_HEADER"/> in constant time.
/// </summary>
/// <remarks>
/// Non-standard endpoint authorization: Validates the <c>X-Internal-Api-Key</c> shared secret header using
/// <see cref="CryptographicOperations.FixedTimeEquals(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>. When no key is
/// configured, it fails closed (<c>403 Forbidden</c>) unless running in <c>Development</c> or open test mode
/// (<see cref="ApiConstants.ALLOW_ANONYMOUS_ADMIN_ACCESS_KEY"/>).
/// <para>What we gain (Pros): Zero-friction local testing while keeping constant-time shared-secret enforcement whenever a key is configured. What we lose (Cons): Shared-secret rotation requires coordinated updates across internal callers.</para>
/// </remarks>
public sealed class InternalApiKeyFilter : IEndpointFilter
{
        /// <summary>
        /// ScreenManager configuration options containing the expected <see cref="ScreenManagerOptions.InternalApiKey"/>.
        /// </summary>
        private readonly IOptions<ScreenManagerOptions> _options;

        /// <summary>
        /// Host environment used to decide whether an unconfigured key permits Development pass-through.
        /// </summary>
        private readonly IHostEnvironment _environment;

        /// <summary>
        /// Application configuration checked for <see cref="ApiConstants.ALLOW_ANONYMOUS_ADMIN_ACCESS_KEY"/> open test mode.
        /// </summary>
        private readonly IConfiguration _configuration;

        /// <summary>
        /// Initializes a new instance of <see cref="InternalApiKeyFilter"/>.
        /// </summary>
        /// <param name="options">Configured <see cref="ScreenManagerOptions"/> snapshot.</param>
        /// <param name="environment">Current ASP.NET Core hosting environment.</param>
        /// <param name="configuration">Application configuration for checking open test mode.</param>
        public InternalApiKeyFilter(
                IOptions<ScreenManagerOptions> options,
                IHostEnvironment environment,
                IConfiguration configuration)
        {
                this._options = options;
                this._environment = environment;
                this._configuration = configuration;
        }

        /// <summary>
        /// Intercepts the endpoint invocation to validate <c>X-Internal-Api-Key</c> before delegating to the handler.
        /// </summary>
        /// <param name="context">The invocation context for the guarded internal endpoint.</param>
        /// <param name="next">Delegate invoking the remaining filter pipeline and endpoint handler.</param>
        /// <returns>
        /// <c>403 Forbidden</c> when unconfigured outside Development/test mode, <c>401 Unauthorized</c> when the header is missing
        /// or mismatched, or the result of <paramref name="next"/> when authorized.
        /// </returns>
        public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
                string? configuredKey = this._options.Value.InternalApiKey;
                if (string.IsNullOrWhiteSpace(value: configuredKey))
                {
                        bool allowOpenTestAccess = this._configuration.GetValue<bool>(key: ApiConstants.ALLOW_ANONYMOUS_ADMIN_ACCESS_KEY);

                        // Fail closed with 403 outside Development unless open test mode is explicitly enabled.
                        if (!this._environment.IsDevelopment() && !allowOpenTestAccess)
                        {
                                return ValueTask.FromResult<object?>(result: Results.StatusCode(statusCode: StatusCodes.Status403Forbidden));
                        }

                        // Allow unauthenticated local/test calls when no key has been provisioned.
                        return next(context: context);
                }

                // Require the X-Internal-Api-Key header whenever a secret is configured (401 when missing/mismatched).
                if (!context.HttpContext.Request.Headers.TryGetValue(key: ApiConstants.INTERNAL_API_KEY_HEADER, value: out var headerValues))
                {
                        return ValueTask.FromResult<object?>(result: Results.Unauthorized());
                }

                // Compare UTF-8 bytes in constant time to prevent timing side-channel leaks.
                string presented = headerValues.ToString();
                if (!ConstantTimeEquals(left: presented, right: configuredKey))
                {
                        return ValueTask.FromResult<object?>(result: Results.Unauthorized());
                }

                return next(context: context);
        }

        /// <summary>
        /// Performs a constant-time UTF-8 comparison of two secret strings.
        /// </summary>
        /// <param name="left">The presented header value.</param>
        /// <param name="right">The configured expected secret.</param>
        /// <returns><see langword="true"/> if both strings have identical UTF-8 byte length and content; otherwise, <see langword="false"/>.</returns>
        private static bool ConstantTimeEquals(string left, string right)
        {
                byte[] leftBytes = Encoding.UTF8.GetBytes(s: left);
                byte[] rightBytes = Encoding.UTF8.GetBytes(s: right);

                // Length check avoids FixedTimeEquals ArgumentException on mismatched spans; secret length is non-sensitive here.
                return leftBytes.Length == rightBytes.Length
                        && CryptographicOperations.FixedTimeEquals(left: leftBytes, right: rightBytes);
        }
}


using Microsoft.Extensions.Options;

namespace ScreenManagerService.Sdk.Clients;

/// <summary>
/// Validates <see cref="ScreenManagerClientOptions"/> on application startup via <c>ValidateOnStart</c>.
/// </summary>
/// <remarks>
/// Uses <see cref="IValidateOptions{TOptions}"/> instead of DataAnnotations so absolute HTTP/HTTPS URI scheme rules
/// and positive integer timeout bounds can be enforced explicitly without reflection overhead.
/// <para>
/// Pros: Strict HTTP/HTTPS scheme checking and fast startup failure with clear configuration keys.
/// Cons: Does not validate <see cref="ScreenManagerClientOptions.InternalApiKey"/> presence because Blazor WASM and
/// admin/screen callers legitimately omit it.
/// </para>
/// </remarks>
public sealed class ScreenManagerClientOptionsValidator : IValidateOptions<ScreenManagerClientOptions>
{
        /// <summary>
        /// Validates that <see cref="ScreenManagerClientOptions.BaseAddress"/> is an absolute HTTP/HTTPS URI and that
        /// <see cref="ScreenManagerClientOptions.RequestTimeoutSeconds"/> is strictly positive.
        /// </summary>
        /// <param name="name">Optional named options instance name (unused for default unnamed options).</param>
        /// <param name="options">The bound <see cref="ScreenManagerClientOptions"/> instance to validate.</param>
        /// <returns>
        /// <see cref="ValidateOptionsResult.Success"/> when all constraints pass, or a failed
        /// <see cref="ValidateOptionsResult"/> describing the invalid setting.
        /// </returns>
        public ValidateOptionsResult Validate(string? name, ScreenManagerClientOptions options)
        {
                // Reject empty BaseAddress early so HttpClient configuration never crashes later with an opaque UriFormatException.
                if (string.IsNullOrWhiteSpace(value: options.BaseAddress))
                {
                        return ValidateOptionsResult.Fail(failureMessage: "ScreenManagerClient:BaseAddress must be configured.");
                }

                // Require an absolute HTTP/HTTPS URI; relative paths or non-HTTP schemes (e.g., file://) cannot target the API.
                if (!Uri.TryCreate(uriString: options.BaseAddress, uriKind: UriKind.Absolute, result: out Uri? parsed)
                        || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
                {
                        return ValidateOptionsResult.Fail(failureMessage: "ScreenManagerClient:BaseAddress must be an absolute HTTP or HTTPS URI.");
                }

                // Reject zero or negative timeouts because HttpClient.Timeout requires a positive TimeSpan (or InfiniteTimeSpan).
                if (options.RequestTimeoutSeconds <= 0)
                {
                        return ValidateOptionsResult.Fail(failureMessage: "ScreenManagerClient:RequestTimeoutSeconds must be greater than zero.");
                }

                // InternalApiKey is intentionally optional because admin/screen-only callers and Development hosts may omit it.
                return ValidateOptionsResult.Success;
        }
}


namespace ScreenServer.Application.Options;

using Microsoft.Extensions.Options;

/// <summary>
/// Validates <see cref="ScreenServerOptions"/> on application startup to fail fast on invalid proxy URLs or intervals.
/// </summary>
public sealed class ScreenServerOptionsValidator : IValidateOptions<ScreenServerOptions>
{
        /// <summary>
        /// Validates the configured Screen Server options instance.
        /// </summary>
        /// <param name="name">The options instance name.</param>
        /// <param name="options">The options instance to validate.</param>
        /// <returns>A validation result indicating success or specific configuration failures.</returns>
        public ValidateOptionsResult Validate(string? name, ScreenServerOptions options)
        {
                ArgumentNullException.ThrowIfNull(argument: options);

                // Collect every invalid setting instead of failing on the first one so operators see all misconfigurations at once.
                List<string> failures = new();

                if (string.IsNullOrWhiteSpace(value: options.NodeId))
                {
                        failures.Add(item: "ScreenServer:NodeId must not be empty.");
                }

                if (string.IsNullOrWhiteSpace(value: options.DataDirectory))
                {
                        failures.Add(item: "ScreenServer:DataDirectory must not be empty.");
                }

                // All three upstream endpoints are injected into typed HttpClients at startup and must be valid HTTP(S) URLs.
                this.ValidateAbsoluteHttpUrl(
                        value: options.ScreenManagerProxyBaseUrl,
                        settingName: "ScreenServer:ScreenManagerProxyBaseUrl",
                        failures: failures);
                // All three upstream endpoints are injected into typed HttpClients at startup and must be valid HTTP(S) URLs.
                this.ValidateAbsoluteHttpUrl(
                        value: options.HighscoreHubProxyBaseUrl,
                        settingName: "ScreenServer:HighscoreHubProxyBaseUrl",
                        failures: failures);
                // All three upstream endpoints are injected into typed HttpClients at startup and must be valid HTTP(S) URLs.
                this.ValidateAbsoluteHttpUrl(
                        value: options.LocalHighscoreBaseUrl,
                        settingName: "ScreenServer:LocalHighscoreBaseUrl",
                        failures: failures);

                if (options.HeartbeatIntervalSeconds < 1)
                {
                        failures.Add(item: "ScreenServer:HeartbeatIntervalSeconds must be at least 1.");
                }

                if (options.HubTimeoutSeconds < 1)
                {
                        failures.Add(item: "ScreenServer:HubTimeoutSeconds must be at least 1.");
                }

                return failures.Count > 0
                        ? ValidateOptionsResult.Fail(failures: failures)
                        : ValidateOptionsResult.Success;
        }

        /// <summary>
        /// Ensures an upstream service base URL can be parsed as an absolute HTTP or HTTPS URI.
        /// </summary>
        /// <param name="value">Configured URL string.</param>
        /// <param name="settingName">Configuration key name shown in startup error messages.</param>
        /// <param name="failures">Accumulator for validation error messages.</param>
        private void ValidateAbsoluteHttpUrl(string value, string settingName, List<string> failures)
        {
                if (!Uri.TryCreate(uriString: value, uriKind: UriKind.Absolute, result: out Uri? parsedUri))
                {
                        failures.Add(item: $"{settingName} must be an absolute HTTP or HTTPS URL.");
                        return;
                }

                if (parsedUri.Scheme != Uri.UriSchemeHttp && parsedUri.Scheme != Uri.UriSchemeHttps)
                {
                        failures.Add(item: $"{settingName} must use HTTP or HTTPS.");
                }
        }
}


using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Refit;
using ScreenManagerService.Sdk.Authentication;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Common;
using ScreenManagerService.Sdk.Protocol;

namespace ScreenManagerService.Sdk;

/// <summary>
/// Provides <see cref="IServiceCollection"/> extension methods for registering <see cref="IScreenManagerClient"/>
/// and its configured Refit HTTP pipeline.
/// </summary>
/// <remarks>
/// Callers in server-to-server services (such as <c>ContentService</c>) or Blazor WebAssembly apps should chain any
/// required authentication <see cref="HttpMessageHandler"/> registrations onto the returned
/// <see cref="IHttpClientBuilder"/> (for example, to attach admin or screen bearer tokens). Never populate
/// <see cref="ScreenManagerClientOptions.InternalApiKey"/> in browser-hosted Blazor WASM deployments.
/// </remarks>
public static class DependencyInjection
{
        /// <summary>
        /// Registers <see cref="IScreenManagerClient"/> using configuration bound from the
        /// <see cref="SdkConstants.CONFIG_SECTION_NAME"/> (<c>"ScreenManagerClient"</c>) section.
        /// </summary>
        /// <remarks>
        /// Options validation runs eagerly on host startup via <c>ValidateOnStart</c> using
        /// <see cref="ScreenManagerClientOptionsValidator"/> so misconfigured base URIs or timeouts fail fast.
        /// </remarks>
        /// <param name="services">The target DI service collection.</param>
        /// <param name="configuration">Application configuration containing the <c>ScreenManagerClient</c> section.</param>
        /// <returns>
        /// An <see cref="IHttpClientBuilder"/> for the underlying <see cref="IScreenManagerEndpoints"/> Refit client,
        /// allowing callers to attach resilience handlers, auth delegating handlers, or logging.
        /// </returns>
        public static IHttpClientBuilder AddScreenManagerClient(this IServiceCollection services, IConfiguration configuration)
        {
                // Bind options from the standard "ScreenManagerClient" section and enforce startup validation
                // so invalid BaseAddress or timeout settings fail at boot rather than on first request.
                // Pros: Fails fast during host startup instead of surfacing configuration bugs on the first live HTTP call.
                // Cons: Hosts without a valid ScreenManagerClient:BaseAddress at boot will fail startup validation even if the client is unused.
                services.AddOptions<ScreenManagerClientOptions>()
                        .Bind(config: configuration.GetSection(key: SdkConstants.CONFIG_SECTION_NAME))
                        .ValidateOnStart();

                return RegisterClientCore(services: services);
        }

        /// <summary>
        /// Registers <see cref="IScreenManagerClient"/> using an explicit programmatic options callback.
        /// </summary>
        /// <remarks>
        /// Prefer this overload in Blazor WebAssembly clients or unit tests where settings are supplied in code
        /// rather than loaded from <see cref="IConfiguration"/>.
        /// </remarks>
        /// <param name="services">The target DI service collection.</param>
        /// <param name="configureOptions">Delegate configuring <see cref="ScreenManagerClientOptions"/>.</param>
        /// <returns>
        /// An <see cref="IHttpClientBuilder"/> for the underlying <see cref="IScreenManagerEndpoints"/> Refit client,
        /// allowing callers to chain additional <see cref="HttpMessageHandler"/> registrations.
        /// </returns>
        public static IHttpClientBuilder AddScreenManagerClient(
                this IServiceCollection services,
                Action<ScreenManagerClientOptions> configureOptions)
        {
                // Configure options inline while still enforcing ValidateOnStart via ScreenManagerClientOptionsValidator.
                services.AddOptions<ScreenManagerClientOptions>()
                        .Configure(configureOptions: configureOptions)
                        .ValidateOnStart();

                return RegisterClientCore(services: services);
        }

        /// <summary>
        /// Registers shared validator, typed client facade, and Refit HTTP client services.
        /// </summary>
        /// <param name="services">The target DI service collection.</param>
        /// <returns>The <see cref="IHttpClientBuilder"/> configured for <see cref="IScreenManagerEndpoints"/>.</returns>
        private static IHttpClientBuilder RegisterClientCore(IServiceCollection services)
        {
                // Register options validator as singleton so ValidateOnStart resolves it once per container.
                services.AddSingleton<IValidateOptions<ScreenManagerClientOptions>, ScreenManagerClientOptionsValidator>();
                // Register the high-level facade as transient while IHttpClientFactory manages the underlying
                // HttpMessageHandler pool; this avoids socket exhaustion and remains compatible with scoped/transient auth handlers.
                // Pros: Consumers inject IScreenManagerClient without referencing Refit or handling raw ApiException.
                // Cons: Callers needing custom HTTP headers (such as Bearer tokens) must configure the returned IHttpClientBuilder.
                services.AddTransient<IScreenManagerClient, ScreenManagerClient>();

                // Wire Refit with custom unbuffered settings and bounded ProblemDetails error mapping,
                // then configure BaseAddress and Timeout from ScreenManagerClientOptions.
                return services
                        .AddRefitClient<IScreenManagerEndpoints>(settingsAction: _ => RefitSettingsFactory.Create())
                        .ConfigureHttpClient(configureClient: ConfigureHttpClient);
        }

        /// <summary>
        /// Applies validated <see cref="ScreenManagerClientOptions"/> to the generated Refit <see cref="HttpClient"/>.
        /// </summary>
        /// <param name="serviceProvider">Service provider used to resolve <see cref="IOptions{TOptions}"/>.</param>
        /// <param name="client">The <see cref="HttpClient"/> instance being initialized by <see cref="IHttpClientFactory"/>.</param>
        private static void ConfigureHttpClient(IServiceProvider serviceProvider, HttpClient client)
        {
                ScreenManagerClientOptions options = serviceProvider
                        .GetRequiredService<IOptions<ScreenManagerClientOptions>>()
                        .Value;

                // Why: Refit route attributes on IScreenManagerEndpoints begin with a leading '/'; trimming any
                // trailing slash on BaseAddress prevents double-slash URLs and avoids path-segment surprises.
                string normalizedBase = options.BaseAddress.TrimEnd(trimChar: '/');

                // Set absolute base address and per-request HTTP timeout (each HTTP attempt) from validated options.
                client.BaseAddress = new Uri(uriString: normalizedBase, uriKind: UriKind.Absolute);
                client.Timeout = TimeSpan.FromSeconds(seconds: options.RequestTimeoutSeconds);
        }

        /// <summary>
        /// Attaches an optional <see cref="ScreenTokenDelegatingHandler"/> to the <see cref="IScreenManagerClient"/>
        /// HTTP pipeline so screen-authenticated requests automatically include <c>Bearer scr_&lt;id&gt;.&lt;secret&gt;</c>
        /// without affecting callers that already supply an <c>Authorization</c> header or use <c>X-Internal-Api-Key</c>.
        /// </summary>
        /// <param name="builder">The <see cref="IHttpClientBuilder"/> returned by <see cref="AddScreenManagerClient(IServiceCollection, IConfiguration)"/>.</param>
        /// <param name="tokenResolver">Scoped-safe delegate resolving the current screen token per request.</param>
        /// <returns>The same <see cref="IHttpClientBuilder"/> for further chaining.</returns>
        public static IHttpClientBuilder AddScreenTokenHandler(
                this IHttpClientBuilder builder,
                Func<IServiceProvider, CancellationToken, ValueTask<string?>> tokenResolver)
        {
                ArgumentNullException.ThrowIfNull(argument: builder);
                ArgumentNullException.ThrowIfNull(argument: tokenResolver);

                return builder.AddHttpMessageHandler(configureHandler: sp => new ScreenTokenDelegatingHandler(
                        scopeFactory: sp.GetRequiredService<IServiceScopeFactory>(),
                        tokenResolver: tokenResolver));
        }

        /// <summary>
        /// Attaches an optional <see cref="ScreenTokenDelegatingHandler"/> using a service-independent token delegate.
        /// </summary>
        /// <param name="builder">The <see cref="IHttpClientBuilder"/> returned by <see cref="AddScreenManagerClient(IServiceCollection, IConfiguration)"/>.</param>
        /// <param name="tokenResolver">Delegate resolving the current screen token per request.</param>
        /// <returns>The same <see cref="IHttpClientBuilder"/> for further chaining.</returns>
        public static IHttpClientBuilder AddScreenTokenHandler(
                this IHttpClientBuilder builder,
                Func<CancellationToken, ValueTask<string?>> tokenResolver)
        {
                ArgumentNullException.ThrowIfNull(argument: tokenResolver);

                return builder.AddScreenTokenHandler(tokenResolver: (_, ct) => tokenResolver(arg: ct));
        }
}


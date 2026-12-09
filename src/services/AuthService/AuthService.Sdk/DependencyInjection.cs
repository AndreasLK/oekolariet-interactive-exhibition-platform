using AuthService.Sdk.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace AuthService.Sdk;

public static class DependencyInjection
{
        public static IServiceCollection AddAuthServiceSdk(
                this IServiceCollection services,
                Uri origin)
        {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(origin);

                services.AddScoped(
                        implementationFactory: _ => new AuthSessionClient(
                                origin: origin));

                services.AddScoped(
                        implementationFactory: provider => new AccountApiClient(
                                session: provider.GetRequiredService<AuthSessionClient>(),
                                origin: origin));

                return services;
        }


        // Register an authenticated HTTP client for a specific API client.
        public static IServiceCollection AddAuthenticatedApiHttpClient<TClient>(
                this IServiceCollection services,
                Uri browserOrigin,
                Uri apiAddress,
                string allowedPath,
                Func<HttpClient, TClient> createClient,
                bool allowLoopbackDevelopment = false)
                where TClient : class
        {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(browserOrigin);
                ArgumentNullException.ThrowIfNull(apiAddress);
                ArgumentNullException.ThrowIfNull(createClient);

                bool sameOrigin =
                        browserOrigin.GetLeftPart(UriPartial.Authority)
                        == apiAddress.GetLeftPart(UriPartial.Authority);

                bool localDevelopment =
                        allowLoopbackDevelopment
                        && browserOrigin.IsLoopback
                        && apiAddress.IsLoopback;

                if (!sameOrigin && !localDevelopment)
                {
                        throw new InvalidOperationException(
                                message: "Untrusted API address.");
                }

                if (string.IsNullOrWhiteSpace(allowedPath)
                        || !allowedPath.StartsWith('/')
                        || allowedPath.TrimEnd('/').Length == 0)
                {
                        throw new ArgumentException(
                                message: "An explicit API path is required.",
                                paramName: nameof(allowedPath));
                }

                // Isolate HTTP clients by type to avoid replacing other registrations.
                services.AddKeyedScoped<HttpClient>(
                        serviceKey: typeof(TClient),
                        implementationFactory: (provider, _) =>
                                new HttpClient(
                                        handler: new BearerTokenHandler(
                                                session: provider.GetRequiredService<AuthSessionClient>(),
                                                origin: apiAddress,
                                                allowedPath: allowedPath)
                                        {
                                                InnerHandler = new HttpClientHandler()
                                        })
                                {
                                        BaseAddress = apiAddress
                                });

                services.AddScoped<TClient>(
                        implementationFactory: provider =>
                                createClient(
                                        provider.GetRequiredKeyedService<HttpClient>(
                                                typeof(TClient))));

                return services;
        }
}

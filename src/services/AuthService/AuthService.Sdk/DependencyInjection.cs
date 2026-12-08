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


        // Adapt existing API clients without exposing session internals.
        public static IServiceCollection AddAuthenticatedApiHttpClient(
                this IServiceCollection services,
                Uri browserOrigin,
                Uri apiAddress,
                string allowedPath,
                bool allowLoopbackDevelopment = false)
        {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(browserOrigin);
                ArgumentNullException.ThrowIfNull(apiAddress);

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

                services.AddScoped<HttpClient>(
                        implementationFactory: provider =>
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

                return services;
        }
}

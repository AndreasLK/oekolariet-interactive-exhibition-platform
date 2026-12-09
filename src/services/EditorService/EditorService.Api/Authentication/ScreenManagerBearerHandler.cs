using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using ScreenManagerService.Sdk.Clients;

namespace EditorService.Api.Authentication;

// Propagates the authenticated user's JWT to trusted ScreenManager
// endpoints without coupling the existing SDK to authentication.

public sealed class ScreenManagerBearerHandler : DelegatingHandler
{
        private readonly IHttpContextAccessor _contextAccessor;
        private readonly IOptions<ScreenManagerClientOptions> _options;


        public ScreenManagerBearerHandler(
                IHttpContextAccessor contextAccessor,
                IOptions<ScreenManagerClientOptions> options)
        {
                this._contextAccessor = contextAccessor;
                this._options = options;
        }


        protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
                Uri trustedAddress = new(
                        uriString: this._options.Value.BaseAddress);

                Uri? destination = request.RequestUri;

                // Never forward credentials to an unrelated service.
                if (destination is null
                        || !destination.IsAbsoluteUri
                        || destination.GetLeftPart(UriPartial.Authority)
                                != trustedAddress.GetLeftPart(UriPartial.Authority))
                {
                        throw new InvalidOperationException(
                                message: "Untrusted ScreenManager destination.");
                }

                HttpContext? context = this._contextAccessor.HttpContext;

                // Resolve the authenticated user for each individual request.
                if (context?.User.Identity?.IsAuthenticated == true
                        && IsSupportedOperation(request: request)
                        && AuthenticationHeaderValue.TryParse(
                                input: context.Request.Headers.Authorization.ToString(),
                                parsedValue: out AuthenticationHeaderValue? authorization)
                        && authorization is not null
                        && string.Equals(
                                a: authorization.Scheme,
                                b: "Bearer",
                                comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        request.Headers.Authorization = authorization;
                }

                return base.SendAsync(
                        request: request,
                        cancellationToken: cancellationToken);
        }


        private static bool IsSupportedOperation(
                HttpRequestMessage request)
        {
                string path = request.RequestUri!.AbsolutePath
                        .TrimEnd('/');

                // Only forward user tokens for screen listing and publishing.
                return (request.Method == HttpMethod.Get
                                && path == "/api/v1/screens")
                        || (request.Method == HttpMethod.Post
                                && path.StartsWith(
                                        value: "/api/v1/screens/",
                                        comparisonType: StringComparison.Ordinal)
                                && path.EndsWith(
                                        value: "/forward",
                                        comparisonType: StringComparison.Ordinal));
        }
}

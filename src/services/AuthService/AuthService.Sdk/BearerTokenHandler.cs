using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace AuthService.Sdk;

// Shared browser handler for authenticated API requests.
public sealed class BearerTokenHandler : DelegatingHandler
{
        private readonly AuthSessionClient _session;
        private readonly Uri _origin;
        private readonly string _allowedPath;


        public BearerTokenHandler(
                AuthSessionClient session,
                Uri origin,
                string allowedPath)
        {
                this._session = session;
                this._origin = origin;
                this._allowedPath = allowedPath.TrimEnd('/');
        }


        protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
                Uri? destination = request.RequestUri;

                // Only attach credentials to explicitly trusted API destinations.
                if (destination is null
                        || !destination.IsAbsoluteUri
                        || destination.GetLeftPart(UriPartial.Authority)
                                != this._origin.GetLeftPart(UriPartial.Authority)
                        || !this.IsAllowedPath(destination.AbsolutePath))
                {
                        throw new InvalidOperationException(
                                message: "Untrusted API destination.");
                }

                string? token = await this._session.GetAccessTokenAsync(
                        cancellationToken: cancellationToken);

                if (token is null)
                {
                        return new HttpResponseMessage(
                                statusCode: HttpStatusCode.Unauthorized);
                }

                request.Headers.Authorization =
                        new AuthenticationHeaderValue(
                                scheme: "Bearer",
                                parameter: token);

                // Protected API requests use JWT, not refresh cookies.
                request.SetBrowserRequestCredentials(
                        BrowserRequestCredentials.Omit);

                request.SetBrowserRequestOption(
                        "redirect",
                        "error");

                HttpResponseMessage response =
                        await base.SendAsync(
                                request: request,
                                cancellationToken: cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                        await this._session.TryRefreshAfterUnauthorizedAsync(
                                rejectedAccessToken: token,
                                cancellationToken: cancellationToken);
                }

                // Never automatically replay failed write requests.
                return response;
        }


        private bool IsAllowedPath(string path)
        {
                // Match complete path segments, not unrelated route prefixes.
                return path.Equals(
                                value: this._allowedPath,
                                comparisonType: StringComparison.Ordinal)
                        || path.StartsWith(
                                value: this._allowedPath + "/",
                                comparisonType: StringComparison.Ordinal);
        }
}

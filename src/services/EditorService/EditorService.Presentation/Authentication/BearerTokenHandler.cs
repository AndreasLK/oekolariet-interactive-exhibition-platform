using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace EditorService.Presentation.Authentication;

// Attaches access tokens to trusted Editor API requests
// without exposing authentication details to the Editor SDK.

public sealed class BearerTokenHandler : DelegatingHandler
{
        private readonly AuthSessionClient _session;
        private readonly Uri _origin;


        public BearerTokenHandler(
                AuthSessionClient session,
                Uri origin)
        {
                this._session = session;
                this._origin = origin;
        }


        protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
                Uri? destination = request.RequestUri;

                // Never forward credentials to an unrelated service.
                if (destination is null
                        || !destination.IsAbsoluteUri
                        || destination.GetLeftPart(UriPartial.Authority)
                                != this._origin.GetLeftPart(UriPartial.Authority)
                        || !destination.AbsolutePath.StartsWith(
                                value: "/api/v1/",
                                comparisonType: StringComparison.Ordinal))
                {
                        throw new InvalidOperationException(
                                message: "Untrusted Editor API destination.");
                }

                string? token = await this._session.GetAccessTokenAsync(
                        cancellationToken: cancellationToken);

                if (token is null)
                {
                        return new HttpResponseMessage(
                                statusCode: HttpStatusCode.Unauthorized);
                }

                request.Headers.Authorization = new AuthenticationHeaderValue(
                        scheme: "Bearer",
                        parameter: token);

                // Editor requests need the JWT, not the refresh cookie.
                request.SetBrowserRequestCredentials(
                        BrowserRequestCredentials.Omit);

                request.SetBrowserRequestOption("redirect", "error");

                HttpResponseMessage response =
                        await base.SendAsync(
                                request: request,
                                cancellationToken: cancellationToken);

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                        await this._session.InvalidateAsync(
                                accessToken: token);
                }

                // Do not automatically replay failed write requests.
                return response;
        }
}

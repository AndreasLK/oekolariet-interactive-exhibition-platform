namespace HighscoreService.Sdk.Client
{
        /// <summary>
        /// Attaches the <c>X-Internal-Api-Key</c> header to primary Hub requests for server-to-server authentication.
        /// Never use this handler in browser-hosted Blazor WebAssembly clients or on Screen fallback clients.
        /// </summary>
        /// <remarks>
        /// Trade-off: Isolated to the primary Hub <see cref="HttpClient"/> in <see cref="DependencyInjection"/>
        /// so internal service secrets never leak to unauthenticated LAN Screen nodes on failover.
        /// </remarks>
        /// <param name="apiKey">Configured internal service API key.</param>
        internal sealed class InternalApiKeyDelegatingHandler(string apiKey) : DelegatingHandler
        {
                /// <summary>
                /// HTTP header carrying the shared internal service API key.
                /// </summary>
                public const string HEADER_NAME = "X-Internal-Api-Key";

                private readonly string _apiKey = apiKey;

                /// <inheritdoc />
                protected override Task<HttpResponseMessage> SendAsync(
                        HttpRequestMessage request,
                        CancellationToken cancellationToken)
                {
                        if (!string.IsNullOrWhiteSpace(value: this._apiKey)
                                && !request.Headers.Contains(name: HEADER_NAME))
                        {
                                request.Headers.Add(name: HEADER_NAME, value: this._apiKey);
                        }

                        return base.SendAsync(request: request, cancellationToken: cancellationToken);
                }
        }
}


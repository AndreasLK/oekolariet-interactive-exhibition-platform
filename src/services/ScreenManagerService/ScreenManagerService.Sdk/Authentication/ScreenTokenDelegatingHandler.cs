using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;

namespace ScreenManagerService.Sdk.Authentication;

/// <summary>
/// Optional <see cref="DelegatingHandler"/> that attaches a <c>Bearer scr_&lt;id&gt;.&lt;secret&gt;</c> header
/// to outbound <see cref="Clients.IScreenManagerClient"/> requests when no <c>Authorization</c> header is already present.
/// </summary>
/// <remarks>
/// Resolves tokens inside a fresh <see cref="AsyncServiceScope"/> per request so <see cref="IHttpClientFactory"/>
/// handler pooling never captures scoped token-store services as captive dependencies.
/// </remarks>
public sealed class ScreenTokenDelegatingHandler : DelegatingHandler
{
        private const string BEARER_SCHEME = "Bearer";

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly Func<IServiceProvider, CancellationToken, ValueTask<string?>> _tokenResolver;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenTokenDelegatingHandler"/>.
        /// </summary>
        /// <param name="scopeFactory">Scope factory used to resolve scoped token providers safely per request.</param>
        /// <param name="tokenResolver">Delegate returning the current screen bearer token (<c>scr_&lt;id&gt;.&lt;secret&gt;</c>), or <see langword="null"/> when unavailable.</param>
        public ScreenTokenDelegatingHandler(
                IServiceScopeFactory scopeFactory,
                Func<IServiceProvider, CancellationToken, ValueTask<string?>> tokenResolver)
        {
                ArgumentNullException.ThrowIfNull(argument: scopeFactory);
                ArgumentNullException.ThrowIfNull(argument: tokenResolver);

                this._scopeFactory = scopeFactory;
                this._tokenResolver = tokenResolver;
        }

        /// <inheritdoc/>
        protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
                // Preserve any caller-supplied Authorization header (such as an Admin JWT) without overwriting it.
                if (request.Headers.Authorization is null)
                {
                        await using AsyncServiceScope scope = this._scopeFactory.CreateAsyncScope();
                        string? token = await this._tokenResolver(arg1: scope.ServiceProvider, arg2: cancellationToken)
                                .ConfigureAwait(continueOnCapturedContext: false);

                        if (!string.IsNullOrWhiteSpace(value: token))
                        {
                                // Strip an optional "Bearer " prefix so callers can return either raw scr_<id>.<secret> or full header values.
                                string trimmed = token.Trim();
                                string rawToken = trimmed.StartsWith(value: $"{BEARER_SCHEME} ", comparisonType: StringComparison.OrdinalIgnoreCase)
                                        ? trimmed[(BEARER_SCHEME.Length + 1)..].Trim()
                                        : trimmed;

                                if (!string.IsNullOrWhiteSpace(value: rawToken))
                                {
                                        request.Headers.Authorization = new AuthenticationHeaderValue(
                                                scheme: BEARER_SCHEME,
                                                parameter: rawToken);
                                }
                        }
                }

                return await base.SendAsync(request: request, cancellationToken: cancellationToken)
                        .ConfigureAwait(continueOnCapturedContext: false);
        }
}

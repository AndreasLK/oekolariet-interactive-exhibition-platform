namespace ScreenServer.Infrastructure.ScreenManager;

using System.Net.Http.Headers;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Domain.Entities;

/// <summary>
/// Attaches the persisted <c>scr_&lt;id&gt;.&lt;secret&gt;</c> bearer token to outbound Screen Manager SDK calls.
/// </summary>
public sealed class ScreenTokenDelegatingHandler : DelegatingHandler
{
        private readonly IScreenIdentityStore _identityStore;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenTokenDelegatingHandler"/>.
        /// </summary>
        /// <param name="identityStore">Identity store holding the enrolled screen credentials.</param>
        public ScreenTokenDelegatingHandler(IScreenIdentityStore identityStore)
        {
                ArgumentNullException.ThrowIfNull(argument: identityStore);
                this._identityStore = identityStore;
        }

        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: request);

                // Preserve any caller-supplied Authorization header (e.g., anonymous enrollment has none; tests may inject custom headers).
                if (request.Headers.Authorization is null)
                {
                        ScreenManagerIdentity? identity = await this._identityStore.LoadAsync(cancellationToken: cancellationToken);

                        if (identity is not null && !string.IsNullOrWhiteSpace(value: identity.Secret))
                        {
                                // Format matches ScreenManagerService's scr_<ScreenId>.<Secret> bearer authentication scheme.
                                request.Headers.Authorization = new AuthenticationHeaderValue(
                                        scheme: "Bearer",
                                        parameter: $"scr_{identity.ScreenId:D}.{identity.Secret}");
                        }
                }

                return await base.SendAsync(request: request, cancellationToken: cancellationToken);
        }
}


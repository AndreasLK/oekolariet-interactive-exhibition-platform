using Microsoft.Extensions.Options;
using Refit;
using ScreenManagerService.Sdk.Exceptions;
using ScreenManagerService.Sdk.Models.Assets.Responses;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenManagerService.Sdk.Protocol;

namespace ScreenManagerService.Sdk.Clients;

/// <summary>
/// Default <see cref="IScreenManagerClient"/> implementation backed by Refit <see cref="IScreenManagerEndpoints"/>.
/// </summary>
/// <remarks>
/// Non-standard Refit wrapping: Instead of injecting Refit's <see cref="IScreenManagerEndpoints"/> directly into
/// consumers or letting raw Refit <see cref="ApiException"/> instances escape, <see cref="ScreenManagerClient"/>
/// wraps the Refit contract, injects <see cref="ScreenManagerClientOptions.InternalApiKey"/> for token validation,
/// and guarantees any <see cref="ApiException"/> is mapped into <see cref="ScreenManagerApiException"/> with parsed
/// <see cref="ScreenManagerProblemDetails"/>.
/// <para>
/// What we gain (Pros): Callers stay decoupled from Refit exception types, automatically supply configured internal API
/// keys, and receive bounded RFC 7807 error details. What we lose (Cons): One extra delegation layer when adding endpoints
/// and wrapping of raw Refit exceptions.
/// </para>
/// </remarks>
public sealed class ScreenManagerClient : IScreenManagerClient
{
        private readonly IScreenManagerEndpoints _endpoints;
        private readonly IOptions<ScreenManagerClientOptions> _options;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenManagerClient"/>.
        /// </summary>
        /// <param name="endpoints">Refit HTTP endpoint proxy targeting <c>ScreenManagerService.Api</c>.</param>
        /// <param name="options">Client options supplying <see cref="ScreenManagerClientOptions.InternalApiKey"/>.</param>
        public ScreenManagerClient(IScreenManagerEndpoints endpoints, IOptions<ScreenManagerClientOptions> options)
        {
                // Store Refit proxy and IOptions wrapper rather than unpacking InternalApiKey eagerly so runtime
                // option reloads are observed and callers that never call ValidateTokenAsync avoid coupling to the key.
                this._endpoints = endpoints;
                this._options = options;
        }

        /// <inheritdoc/>
        public Task<EnrollScreenResponse> EnrollAsync(EnrollScreenRequest request, CancellationToken cancellationToken = default)
        {
                // Forward enrollment payload through ExecuteAsync so HTTP errors normalize to ScreenManagerApiException.
                return ExecuteAsync(call: () => this._endpoints.EnrollAsync(request: request, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenResponse> ApproveAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                // Delegate approval to the Refit endpoint while preserving uniform error mapping.
                return ExecuteAsync(call: () => this._endpoints.ApproveAsync(id: screenId, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenResponse> RevokeAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                // Delegate revocation to the Refit endpoint while preserving uniform error mapping.
                return ExecuteAsync(call: () => this._endpoints.RevokeAsync(id: screenId, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<RotateScreenSecretResponse> RotateSecretAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                // Delegate secret rotation; the one-time secret in the response is returned directly to the caller.
                return ExecuteAsync(call: () => this._endpoints.RotateSecretAsync(id: screenId, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenResponse> UpdateMetadataAsync(Guid screenId, UpdateScreenMetadataRequest request, CancellationToken cancellationToken = default)
        {
                // Delegate partial metadata PATCH update with uniform exception mapping.
                return ExecuteAsync(call: () => this._endpoints.UpdateMetadataAsync(id: screenId, request: request, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Non-standard service authentication: Unlike administrative endpoints that rely on user bearer tokens or screen
        /// endpoints that rely on screen bearer tokens, <see cref="ValidateTokenAsync"/> reads
        /// <see cref="ScreenManagerClientOptions.InternalApiKey"/> from configured options and passes it in the
        /// <c>X-Internal-Api-Key</c> header automatically.
        /// <para>
        /// What we gain (Pros): Downstream services (such as ContentService) validate screen tokens in one call without
        /// manually managing auth headers. What we lose (Cons): Callers must configure <c>InternalApiKey</c> in
        /// non-Development environments, and browser-hosted Blazor WASM apps must never hold this shared secret.
        /// </para>
        /// </remarks>
        public Task<ValidateScreenTokenResponse> ValidateTokenAsync(string token, CancellationToken cancellationToken = default)
        {
                // Security: X-Internal-Api-Key is a shared server-to-server secret injected here from options.
                // Browser-hosted Blazor WASM clients must keep InternalApiKey null and never call this endpoint.
                // Pros: Backend services (e.g., ContentService) validate screen tokens without manually managing headers.
                // Cons: Non-Development APIs reject calls with 401/403 if InternalApiKey is missing from host config.
                return ExecuteAsync(call: () => this._endpoints.ValidateTokenAsync(
                        request: new ValidateScreenTokenRequest(Token: token),
                        internalApiKey: this._options.Value.InternalApiKey,
                        cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenHeartbeatResponse> RecordHeartbeatAsync(Guid screenId, RecordScreenHeartbeatRequest request, CancellationToken cancellationToken = default)
        {
                // Forward screen heartbeat telemetry and command acks with uniform exception mapping.
                return ExecuteAsync(call: () => this._endpoints.RecordHeartbeatAsync(id: screenId, request: request, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<PagedScreensResponse> ListScreensAsync(
                string? registrationStatus = null,
                string? presenceStatus = null,
                string? search = null,
                int page = 1,
                int pageSize = 50,
                CancellationToken cancellationToken = default)
        {
                // Forward optional filter and pagination query parameters to GET /api/v1/screens.
                return ExecuteAsync(call: () => this._endpoints.ListScreensAsync(
                        registrationStatus: registrationStatus,
                        presenceStatus: presenceStatus,
                        search: search,
                        page: page,
                        pageSize: pageSize,
                        cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenResponse> GetScreenAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                // Fetch full screen view with uniform 404/auth exception mapping.
                return ExecuteAsync(call: () => this._endpoints.GetScreenAsync(id: screenId, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenEndpointResponse> GetScreenEndpointAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                // Fetch lightweight endpoint/IP view with uniform 404/auth exception mapping.
                return ExecuteAsync(call: () => this._endpoints.GetScreenEndpointAsync(id: screenId, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ForwardScreenResponse> ForwardRequestAsync(Guid screenId, ForwardScreenRequest request, CancellationToken cancellationToken = default)
        {
                // Forward direct-or-queued request; 200 OK (Direct) and 202 Accepted (Queued) both deserialize to ForwardScreenResponse.
                return ExecuteAsync(call: () => this._endpoints.ForwardRequestAsync(id: screenId, request: request, cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenCommandResponse> AcknowledgeCommandAsync(
                Guid screenId,
                Guid commandId,
                AcknowledgeScreenCommandRequest request,
                CancellationToken cancellationToken = default)
        {
                // Acknowledge queued command execution on behalf of the authenticated screen.
                return ExecuteAsync(call: () => this._endpoints.AcknowledgeCommandAsync(
                        id: screenId,
                        commandId: commandId,
                        request: request,
                        cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public Task<ScreenCommandResponse> GetCommandStatusAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default)
        {
                // Poll current status of a previously queued command.
                return ExecuteAsync(call: () => this._endpoints.GetCommandStatusAsync(
                        id: screenId,
                        commandId: commandId,
                        cancellationToken: cancellationToken));
        }

        /// <inheritdoc/>
        public async Task<ScreenAssetResponse> GetScreenAssetAsync(Guid screenId, Guid imageId, CancellationToken cancellationToken = default)
        {
                // Refit skips ExceptionFactory for Task<HttpResponseMessage>, so map non-2xx responses explicitly via HttpResponseErrorMapper.
                HttpResponseMessage response = await ExecuteAsync(call: () => this._endpoints.GetScreenAssetAsync(
                        id: screenId,
                        imageId: imageId,
                        cancellationToken: cancellationToken)).ConfigureAwait(continueOnCapturedContext: false);

                if (!response.IsSuccessStatusCode)
                {
                        using (response)
                        {
                                Exception? mapped = await HttpResponseErrorMapper.CreateExceptionOrNullAsync(response: response)
                                        .ConfigureAwait(continueOnCapturedContext: false);
                                throw mapped ?? new ScreenManagerApiException(
                                        statusCode: response.StatusCode,
                                        message: $"Screen asset request failed with status {(int)response.StatusCode}.",
                                        problemDetails: null,
                                        rawResponseBody: null);
                        }
                }

                try
                {
                        Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken: cancellationToken)
                                .ConfigureAwait(continueOnCapturedContext: false);

                        return new ScreenAssetResponse(
                                response: response,
                                content: stream,
                                contentType: response.Content.Headers.ContentType?.MediaType,
                                contentLength: response.Content.Headers.ContentLength);
                }
                catch
                {
                        response.Dispose();
                        throw;
                }
        }

        /// <summary>
        /// Invokes a Refit endpoint delegate and normalizes any Refit <see cref="ApiException"/> into
        /// <see cref="ScreenManagerApiException"/>.
        /// </summary>
        /// <typeparam name="T">Deserialized response type.</typeparam>
        /// <param name="call">Delegate invoking the underlying <see cref="IScreenManagerEndpoints"/> method.</param>
        /// <returns>The deserialized response payload.</returns>
        /// <exception cref="ScreenManagerApiException">
        /// Propagated directly when raised by <see cref="HttpResponseErrorMapper"/> or translated from a Refit
        /// <see cref="ApiException"/>.
        /// </exception>
        private static async Task<T> ExecuteAsync<T>(Func<Task<T>> call)
        {
                try
                {
                        // Avoid capturing SynchronizationContext so SDK calls remain safe across ASP.NET and Blazor contexts.
                        return await call().ConfigureAwait(continueOnCapturedContext: false);
                }
                catch (ApiException ex)
                {
                        // Fallback boundary: when RefitSettingsFactory is wired, HttpResponseErrorMapper already throws
                        // ScreenManagerApiException (an HttpRequestException, not ApiException). Catching ApiException here
                        // protects callers when IScreenManagerEndpoints is constructed with default RefitSettings or mocked in tests.
                        // Pros: Guarantees ScreenManagerApiException regardless of how the Refit proxy was constructed.
                        // Cons: Duplicates RFC 7807 ProblemDetails parsing logic between HttpResponseErrorMapper and RefitExceptionMapper.
                        throw RefitExceptionMapper.ToScreenManagerApiException(apiException: ex);
                }
        }
}


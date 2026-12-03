using Refit;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Sdk.Protocol;

/// <summary>
/// Refit wire contract defining the <c>ScreenManagerService.Api</c> HTTP routes, verbs, query parameters, and headers.
/// </summary>
/// <remarks>
/// Non-standard Refit facade pattern: Although this interface is <see langword="public"/> so
/// <see cref="DependencyInjection"/> and Refit's source generator/factory can bind it cleanly, application code should
/// inject <see cref="Clients.IScreenManagerClient"/> rather than <see cref="IScreenManagerEndpoints"/> directly.
/// <para>
/// What we gain (Pros): <see cref="Clients.ScreenManagerClient"/> supplies configured internal API keys, normalizes any
/// fallback Refit <see cref="ApiException"/> into <see cref="Exceptions.ScreenManagerApiException"/>, and shields
/// callers from Refit attributes. What we lose (Cons): A thin pass-through method per endpoint on
/// <see cref="Clients.ScreenManagerClient"/>.
/// </para>
/// </remarks>
public interface IScreenManagerEndpoints
{
        /// <summary>Sends <c>POST /api/v1/screens/enroll</c> to idempotently enroll a screen or refresh a pending registration.</summary>
        /// <param name="request">Enrollment payload containing node identity, optional network addresses, and specs.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Enrollment outcome (<c>201 Created</c> on new registration, <c>200 OK</c> on existing match).</returns>
        [Post(path: "/api/v1/screens/enroll")]
        public Task<EnrollScreenResponse> EnrollAsync(
                [Body] EnrollScreenRequest request,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>POST /api/v1/screens/{id}/approve</c> to approve a pending or revoked screen.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Updated screen view with <c>RegistrationStatus</c> set to <c>"Approved"</c>.</returns>
        [Post(path: "/api/v1/screens/{id}/approve")]
        public Task<ScreenResponse> ApproveAsync(
                Guid id,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>POST /api/v1/screens/{id}/revoke</c> to revoke an enrolled screen's access.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Updated screen view with <c>RegistrationStatus</c> set to <c>"Revoked"</c>.</returns>
        [Post(path: "/api/v1/screens/{id}/revoke")]
        public Task<ScreenResponse> RevokeAsync(
                Guid id,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>POST /api/v1/screens/{id}/rotate-secret</c> to rotate a screen's bearer secret.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Rotation outcome carrying the newly generated one-time plaintext secret.</returns>
        [Post(path: "/api/v1/screens/{id}/rotate-secret")]
        public Task<RotateScreenSecretResponse> RotateSecretAsync(
                Guid id,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>PATCH /api/v1/screens/{id}</c> to update editable administrative metadata and specs.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="request">Partial metadata update payload.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Updated full screen view.</returns>
        [Patch(path: "/api/v1/screens/{id}")]
        public Task<ScreenResponse> UpdateMetadataAsync(
                Guid id,
                [Body] UpdateScreenMetadataRequest request,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>POST /api/v1/screens/auth/validate</c> to validate a screen bearer token in constant time.</summary>
        /// <remarks>
        /// Prefer calling <see cref="Clients.IScreenManagerClient.ValidateTokenAsync"/> so
        /// <see cref="Clients.ScreenManagerClientOptions.InternalApiKey"/> is injected automatically. Never expose or
        /// pass an internal API key from browser-hosted Blazor WebAssembly clients.
        /// </remarks>
        /// <param name="request">Token validation request containing the bearer token.</param>
        /// <param name="internalApiKey">Optional shared secret sent via the <c>X-Internal-Api-Key</c> header.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Validation outcome and resolved screen identity when known.</returns>
        [Post(path: "/api/v1/screens/auth/validate")]
        public Task<ValidateScreenTokenResponse> ValidateTokenAsync(
                [Body] ValidateScreenTokenRequest request,
                [Header(header: "X-Internal-Api-Key")] string? internalApiKey = null,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>POST /api/v1/screens/{id}/heartbeat</c> to record screen telemetry and fetch queued commands.</summary>
        /// <param name="id">Authenticated screen identifier.</param>
        /// <param name="request">Heartbeat telemetry, readiness status, and optional command acknowledgments.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Heartbeat response with server timestamp, presence status, and dispatched commands.</returns>
        [Post(path: "/api/v1/screens/{id}/heartbeat")]
        public Task<ScreenHeartbeatResponse> RecordHeartbeatAsync(
                Guid id,
                [Body] RecordScreenHeartbeatRequest request,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>GET /api/v1/screens</c> to query registered screens with optional filters and pagination.</summary>
        /// <param name="registrationStatus">Optional registration status filter (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>).</param>
        /// <param name="presenceStatus">Optional presence status filter (<c>"Online"</c> or <c>"Offline"</c>).</param>
        /// <param name="search">Optional search string matched against node ID, name, location, or MAC address.</param>
        /// <param name="page">1-based page index.</param>
        /// <param name="pageSize">Maximum page size.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Paginated list of matching screens.</returns>
        [Get(path: "/api/v1/screens")]
        public Task<PagedScreensResponse> ListScreensAsync(
                [Query] string? registrationStatus = null,
                [Query] string? presenceStatus = null,
                [Query] string? search = null,
                [Query] int page = 1,
                [Query] int pageSize = 50,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>GET /api/v1/screens/{id}</c> to retrieve full administrative details for a single screen.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Full screen details and live presence status.</returns>
        [Get(path: "/api/v1/screens/{id}")]
        public Task<ScreenResponse> GetScreenAsync(
                Guid id,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>GET /api/v1/screens/{id}/endpoint</c> to retrieve lightweight network endpoint and presence details.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Endpoint IP/URL resolution response.</returns>
        [Get(path: "/api/v1/screens/{id}/endpoint")]
        public Task<ScreenEndpointResponse> GetScreenEndpointAsync(
                Guid id,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>POST /api/v1/screens/{id}/forward</c> to forward a command directly or enqueue it for heartbeat delivery.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="request">Command payload, delivery mode, readiness override, and optional asset allowlist.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Forwarding outcome (<c>200 OK</c> for direct delivery, <c>202 Accepted</c> when queued).</returns>
        [Post(path: "/api/v1/screens/{id}/forward")]
        public Task<ForwardScreenResponse> ForwardRequestAsync(
                Guid id,
                [Body] ForwardScreenRequest request,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>POST /api/v1/screens/{id}/commands/{commandId}/ack</c> to acknowledge command execution.</summary>
        /// <param name="id">Authenticated screen identifier.</param>
        /// <param name="commandId">Command identifier to acknowledge.</param>
        /// <param name="request">Execution outcome and optional diagnostic message.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Updated command record.</returns>
        [Post(path: "/api/v1/screens/{id}/commands/{commandId}/ack")]
        public Task<ScreenCommandResponse> AcknowledgeCommandAsync(
                Guid id,
                Guid commandId,
                [Body] AcknowledgeScreenCommandRequest request,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>GET /api/v1/screens/{id}/commands/{commandId}</c> to inspect a queued command's status.</summary>
        /// <param name="id">Target screen identifier.</param>
        /// <param name="commandId">Command identifier to retrieve.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Current command metadata and lifecycle state.</returns>
        [Get(path: "/api/v1/screens/{id}/commands/{commandId}")]
        public Task<ScreenCommandResponse> GetCommandStatusAsync(
                Guid id,
                Guid commandId,
                CancellationToken cancellationToken = default);

        /// <summary>Sends <c>GET /api/v1/screens/{id}/assets/{imageId}</c> to stream an allowlisted image asset.</summary>
        /// <param name="id">Authenticated screen identifier.</param>
        /// <param name="imageId">Allowlisted ContentService image identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP call.</param>
        /// <returns>Raw <see cref="HttpResponseMessage"/> for streaming and bounded error mapping.</returns>
        [Get(path: "/api/v1/screens/{id}/assets/{imageId}")]
        public Task<HttpResponseMessage> GetScreenAssetAsync(
                Guid id,
                Guid imageId,
                CancellationToken cancellationToken = default);
}


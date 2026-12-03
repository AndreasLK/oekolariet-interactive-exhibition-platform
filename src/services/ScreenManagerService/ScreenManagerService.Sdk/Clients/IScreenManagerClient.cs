using Microsoft.Extensions.DependencyInjection;
using ScreenManagerService.Sdk.Exceptions;
using ScreenManagerService.Sdk.Models.Assets.Responses;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Sdk.Clients;

/// <summary>
/// Typed, Blazor-WASM-compatible client facade for <c>ScreenManagerService.Api</c>.
/// </summary>
/// <remarks>
/// All non-2xx HTTP responses are normalized into <see cref="ScreenManagerApiException"/> with parsed RFC 7807
/// <see cref="ScreenManagerProblemDetails"/> when available. Callers must supply appropriate authentication headers
/// via <see cref="HttpClient"/> delegating handlers attached to the <see cref="IHttpClientBuilder"/> returned by
/// <see cref="DependencyInjection"/>:
/// <list type="bullet">
/// <item><description>Anonymous: <see cref="EnrollAsync"/>.</description></item>
/// <item><description>Internal API key (<c>X-Internal-Api-Key</c> via <see cref="ScreenManagerClientOptions.InternalApiKey"/>): <see cref="ValidateTokenAsync"/> (server-to-server only; never use in Blazor WASM).</description></item>
/// <item><description>Screen bearer token (<c>scr_&lt;screenId&gt;.&lt;secret&gt;</c>): <see cref="RecordHeartbeatAsync"/> and <see cref="AcknowledgeCommandAsync"/>.</description></item>
/// <item><description>Admin bearer token: <see cref="ApproveAsync"/>, <see cref="RevokeAsync"/>, <see cref="RotateSecretAsync"/>, <see cref="UpdateMetadataAsync"/>, <see cref="ListScreensAsync"/>, <see cref="GetScreenAsync"/>, <see cref="GetScreenEndpointAsync"/>, <see cref="ForwardRequestAsync"/>, and <see cref="GetCommandStatusAsync"/>.</description></item>
/// </list>
/// </remarks>
public interface IScreenManagerClient
{
        /// <summary>
        /// Idempotently enrolls an exhibition screen or refreshes an existing pending enrollment.
        /// </summary>
        /// <remarks>
        /// Targets <c>POST /api/v1/screens/enroll</c> anonymously. Returns a one-time plaintext secret only when
        /// <see cref="EnrollScreenResponse.IsNewRegistration"/> is <see langword="true"/>.
        /// </remarks>
        /// <param name="request">Screen identity, network addresses, and optional hardware specs.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>Enrollment outcome including screen ID, registration status, and optional one-time secret.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the API returns a non-success HTTP status (such as <c>400</c> or <c>429</c>).</exception>
        public Task<EnrollScreenResponse> EnrollAsync(EnrollScreenRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Approves a pending or revoked screen so it can authenticate, send heartbeats, and receive commands.
        /// </summary>
        /// <param name="screenId">Identifier of the screen to approve.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>The updated screen state with <c>RegistrationStatus</c> set to <c>"Approved"</c>.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the screen is not found (<c>404</c>) or caller lacks admin authorization.</exception>
        public Task<ScreenResponse> ApproveAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Revokes an enrolled screen's bearer credentials and marks it offline.
        /// </summary>
        /// <param name="screenId">Identifier of the screen to revoke.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>The updated screen state with <c>RegistrationStatus</c> set to <c>"Revoked"</c>.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the screen is not found (<c>404</c>) or caller lacks admin authorization.</exception>
        public Task<ScreenResponse> RevokeAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Rotates a screen's bearer secret while preserving its current registration status.
        /// </summary>
        /// <param name="screenId">Identifier of the screen whose secret is rotated.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>Rotation outcome containing the newly generated one-time plaintext secret.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the screen is not found (<c>404</c>) or caller lacks admin authorization.</exception>
        public Task<RotateScreenSecretResponse> RotateSecretAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates editable administrative metadata and hardware specifications for a screen.
        /// </summary>
        /// <param name="screenId">Identifier of the screen to update.</param>
        /// <param name="request">Partial metadata update payload.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>The updated full screen view.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown on validation errors (<c>400</c>), missing screen (<c>404</c>), or unauthorized access.</exception>
        public Task<ScreenResponse> UpdateMetadataAsync(Guid screenId, UpdateScreenMetadataRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates a screen bearer token in constant time using the configured internal API key.
        /// </summary>
        /// <remarks>
        /// Targets <c>POST /api/v1/screens/auth/validate</c> and sends
        /// <see cref="ScreenManagerClientOptions.InternalApiKey"/> in the <c>X-Internal-Api-Key</c> header.
        /// Security warning: Never invoke this endpoint or configure <see cref="ScreenManagerClientOptions.InternalApiKey"/>
        /// inside browser-hosted Blazor WebAssembly apps, because client-side bundles and configuration files are
        /// publicly inspectable by end users.
        /// </remarks>
        /// <param name="token">Screen bearer token (<c>scr_&lt;screenId&gt;.&lt;secret&gt;</c>, with or without <c>Bearer </c> prefix).</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>Validation result indicating validity and resolved screen identity when known.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown if the internal API key is rejected (<c>401</c>/<c>403</c>) or the request fails.</exception>
        public Task<ValidateScreenTokenResponse> ValidateTokenAsync(string token, CancellationToken cancellationToken = default);

        /// <summary>
        /// Records a screen heartbeat, updates readiness and telemetry, and returns any newly leased pending commands.
        /// </summary>
        /// <param name="screenId">Identifier of the screen reporting the heartbeat (must match the authenticated screen token).</param>
        /// <param name="request">Current IP/URL telemetry, specs, readiness flag, and optional batch command acknowledgments.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>Server timestamp, presence status, and commands dispatched to the screen.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the screen is unapproved/revoked, missing, or token-screen IDs mismatch (<c>403</c>).</exception>
        public Task<ScreenHeartbeatResponse> RecordHeartbeatAsync(Guid screenId, RecordScreenHeartbeatRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Lists registered screens with optional status/search filters and pagination.
        /// </summary>
        /// <param name="registrationStatus">Optional registration status filter (<c>"Pending"</c>, <c>"Approved"</c>, or <c>"Revoked"</c>).</param>
        /// <param name="presenceStatus">Optional presence status filter (<c>"Online"</c> or <c>"Offline"</c>).</param>
        /// <param name="search">Optional case-insensitive search term matched against node ID, name, location, or MAC address.</param>
        /// <param name="page">1-based page number (defaults to <c>1</c>).</param>
        /// <param name="pageSize">Maximum items per page (defaults to <c>50</c>).</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>Paginated screen collection and total matching count.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the API returns an error status.</exception>
        public Task<PagedScreensResponse> ListScreensAsync(
                string? registrationStatus = null,
                string? presenceStatus = null,
                string? search = null,
                int page = 1,
                int pageSize = 50,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves full administrative details, specs, and live presence status for a single screen.
        /// </summary>
        /// <param name="screenId">Identifier of the screen to fetch.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>The full screen details payload.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the screen is not found (<c>404</c>) or unauthorized.</exception>
        public Task<ScreenResponse> GetScreenAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves the lightweight network endpoint and presence lookup payload for a screen.
        /// </summary>
        /// <param name="screenId">Identifier of the screen to resolve.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>Endpoint addressing and presence status without full hardware specs.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the screen is not found (<c>404</c>) or unauthorized.</exception>
        public Task<ScreenEndpointResponse> GetScreenEndpointAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Forwards an HTTP request directly to an approved screen or queues it for off-LAN heartbeat delivery.
        /// </summary>
        /// <param name="screenId">Identifier of the target screen.</param>
        /// <param name="request">Command routing, payload, delivery mode, readiness override, and optional asset allowlist.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>
        /// Delivery result indicating whether the request went <c>"Direct"</c> (<c>200 OK</c>) or was <c>"Queued"</c> (<c>202 Accepted</c>).
        /// </returns>
        /// <exception cref="ScreenManagerApiException">
        /// Thrown when the screen is busy (<c>409</c> under <c>DirectOnly</c>), unapproved, unreachable, or not found (<c>404</c>).
        /// </exception>
        public Task<ForwardScreenResponse> ForwardRequestAsync(Guid screenId, ForwardScreenRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Explicitly acknowledges execution of a queued command from the target screen.
        /// </summary>
        /// <param name="screenId">Identifier of the authenticated screen acknowledging the command.</param>
        /// <param name="commandId">Identifier of the command to acknowledge.</param>
        /// <param name="request">Success indicator and optional execution result message.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>The updated command record in <c>"Acknowledged"</c> or <c>"Failed"</c> state.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the command/screen is not found (<c>404</c>) or token mismatch occurs (<c>403</c>).</exception>
        public Task<ScreenCommandResponse> AcknowledgeCommandAsync(
                Guid screenId,
                Guid commandId,
                AcknowledgeScreenCommandRequest request,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves the current lifecycle status and timestamps of a queued screen command.
        /// </summary>
        /// <param name="screenId">Identifier of the screen owning the command.</param>
        /// <param name="commandId">Identifier of the command to inspect.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>Current command metadata and status.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when the screen or command is not found (<c>404</c>).</exception>
        public Task<ScreenCommandResponse> GetCommandStatusAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Streams an allowlisted ContentService image asset on behalf of an approved, authenticated screen.
        /// </summary>
        /// <param name="screenId">Identifier of the authenticated screen requesting the asset.</param>
        /// <param name="imageId">Identifier of the allowlisted ContentService image.</param>
        /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
        /// <returns>A disposable <see cref="ScreenAssetResponse"/> wrapping the image stream and content metadata.</returns>
        /// <exception cref="ScreenManagerApiException">Thrown when access is forbidden (<c>403</c>), missing (<c>404</c>), or unauthorized (<c>401</c>).</exception>
        public Task<ScreenAssetResponse> GetScreenAssetAsync(Guid screenId, Guid imageId, CancellationToken cancellationToken = default);
}


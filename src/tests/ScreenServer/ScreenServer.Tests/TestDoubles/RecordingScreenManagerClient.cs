namespace ScreenServer.Tests.TestDoubles;

using System.Collections.Concurrent;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Assets.Responses;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Records Screen Manager command acknowledgements in-memory for integration testing.
/// Admin-only SDK methods throw <see cref="NotSupportedException"/> because ScreenServer never invokes them.
/// </summary>
public sealed class RecordingScreenManagerClient : IScreenManagerClient
{
        private readonly ConcurrentDictionary<Guid, AcknowledgeScreenCommandRequest> _acknowledgements = new();

        /// <summary>
        /// Gets all recorded command acknowledgements keyed by <c>CommandId</c>.
        /// </summary>
        public IReadOnlyDictionary<Guid, AcknowledgeScreenCommandRequest> Acknowledgements => this._acknowledgements;

        /// <summary>
        /// Polls the in-memory acknowledgement dictionary until <paramref name="commandId"/> is recorded by the background worker.
        /// </summary>
        /// <param name="commandId">Expected command identifier.</param>
        /// <param name="timeout">Maximum wait duration.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The recorded acknowledgement request.</returns>
        public async Task<AcknowledgeScreenCommandRequest> WaitForAcknowledgementAsync(
                Guid commandId,
                TimeSpan timeout,
                CancellationToken cancellationToken = default)
        {
                DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(timeSpan: timeout);

                while (DateTimeOffset.UtcNow < deadline)
                {
                        if (this._acknowledgements.TryGetValue(key: commandId, value: out AcknowledgeScreenCommandRequest? recorded))
                        {
                                return recorded;
                        }

                        await Task.Delay(millisecondsDelay: 25, cancellationToken: cancellationToken);
                }

                throw new TimeoutException(message: $"Timed out waiting for acknowledgement of command {commandId:D}.");
        }

        /// <inheritdoc />
        public Task<ScreenCommandResponse> AcknowledgeCommandAsync(
                Guid screenId,
                Guid commandId,
                AcknowledgeScreenCommandRequest request,
                CancellationToken cancellationToken = default)
        {
                this._acknowledgements[commandId] = request;

                return Task.FromResult(result: new ScreenCommandResponse(
                        CommandId: commandId,
                        ScreenId: screenId,
                        CommandType: "UpdateUi",
                        HttpMethod: "POST",
                        TargetPath: "/api/screen/package/deploy-direct",
                        PayloadJson: null,
                        HeadersJson: null,
                        Status: request.Succeeded ? "Acknowledged" : "Failed",
                        ResultMessage: request.ResultMessage,
                        CreatedAtUtc: DateTimeOffset.UtcNow,
                        ExpiresAtUtc: DateTimeOffset.UtcNow.AddMinutes(minutes: 5),
                        DispatchedAtUtc: DateTimeOffset.UtcNow,
                        AcknowledgedAtUtc: DateTimeOffset.UtcNow,
                        IsForced: true));
        }

        /// <inheritdoc />
        public Task<EnrollScreenResponse> EnrollAsync(
                EnrollScreenRequest request,
                CancellationToken cancellationToken = default)
        {
                return Task.FromResult(result: new EnrollScreenResponse(
                        ScreenId: Guid.CreateVersion7(),
                        NodeId: request.NodeId,
                        RegistrationStatus: "Approved",
                        Secret: "test-secret",
                        IsNewRegistration: true));
        }

        /// <inheritdoc />
        public Task<ScreenResponse> ApproveAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ScreenResponse> RevokeAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<RotateScreenSecretResponse> RotateSecretAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ScreenResponse> UpdateMetadataAsync(
                Guid screenId,
                UpdateScreenMetadataRequest request,
                CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ValidateScreenTokenResponse> ValidateTokenAsync(
                string token,
                CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ScreenHeartbeatResponse> RecordHeartbeatAsync(
                Guid screenId,
                RecordScreenHeartbeatRequest request,
                CancellationToken cancellationToken = default)
        {
                return Task.FromResult(result: new ScreenHeartbeatResponse(
                        ScreenId: screenId,
                        ServerTimeUtc: DateTimeOffset.UtcNow,
                        PresenceStatus: "Online",
                        PendingCommands: [],
                        CanAcceptChanges: request.CanAcceptChanges));
        }

        /// <inheritdoc />
        public Task<PagedScreensResponse> ListScreensAsync(
                string? registrationStatus = null,
                string? presenceStatus = null,
                string? search = null,
                int page = 1,
                int pageSize = 50,
                CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ScreenResponse> GetScreenAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ScreenEndpointResponse> GetScreenEndpointAsync(Guid screenId, CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ForwardScreenResponse> ForwardRequestAsync(
                Guid screenId,
                ForwardScreenRequest request,
                CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ScreenCommandResponse> GetCommandStatusAsync(
                Guid screenId,
                Guid commandId,
                CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }

        /// <inheritdoc />
        public Task<ScreenAssetResponse> GetScreenAssetAsync(
                Guid screenId,
                Guid imageId,
                CancellationToken cancellationToken = default)
        {
                throw new NotSupportedException();
        }
}


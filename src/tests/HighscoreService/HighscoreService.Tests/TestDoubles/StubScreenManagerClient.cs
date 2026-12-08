using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Assets.Responses;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace HighscoreService.Tests.TestDoubles
{
        /// <summary>
        /// In-memory <see cref="IScreenManagerClient"/> test double supporting <see cref="ValidateTokenAsync"/>
        /// for Hub authentication unit and integration tests.
        /// </summary>
        internal sealed class StubScreenManagerClient : IScreenManagerClient
        {
                private readonly Dictionary<string, ValidateScreenTokenResponse> _tokens = new(StringComparer.Ordinal);
                private Exception? _validationException;

                /// <summary>
                /// Registers an approved screen token response.
                /// </summary>
                /// <param name="token">Bearer token value (e.g. <c>scr_&lt;id&gt;.&lt;secret&gt;</c>).</param>
                /// <param name="screenId">Resolved screen identifier.</param>
                /// <param name="nodeId">Resolved node identifier.</param>
                public void AllowToken(string token, Guid screenId, string nodeId)
                {
                        this._tokens[token] = new ValidateScreenTokenResponse(
                                IsValid: true,
                                ScreenId: screenId,
                                NodeId: nodeId,
                                RegistrationStatus: "Approved");
                }

                /// <summary>
                /// Marks an existing token as revoked so subsequent validations fail immediately.
                /// </summary>
                /// <param name="token">Bearer token value to revoke.</param>
                public void RevokeToken(string token)
                {
                        if (this._tokens.TryGetValue(token, out ValidateScreenTokenResponse? existing))
                        {
                                this._tokens[token] = existing with { IsValid = false, RegistrationStatus = "Revoked" };
                        }
                }

                /// <summary>
                /// Configures <see cref="ValidateTokenAsync"/> to throw <paramref name="exception"/> to simulate outages.
                /// </summary>
                /// <param name="exception">Exception to throw, or <see langword="null"/> to clear.</param>
                public void SetValidationException(Exception? exception)
                {
                        this._validationException = exception;
                }

                /// <inheritdoc />
                public Task<ValidateScreenTokenResponse> ValidateTokenAsync(string token, CancellationToken cancellationToken = default)
                {
                        if (this._validationException is not null)
                        {
                                throw this._validationException;
                        }

                        if (this._tokens.TryGetValue(token, out ValidateScreenTokenResponse? response))
                        {
                                return Task.FromResult(response);
                        }

                        return Task.FromResult(new ValidateScreenTokenResponse(
                                IsValid: false,
                                ScreenId: null,
                                NodeId: null,
                                RegistrationStatus: null));
                }

                /// <inheritdoc />
                public Task<EnrollScreenResponse> EnrollAsync(EnrollScreenRequest request, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenResponse> ApproveAsync(Guid screenId, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenResponse> RevokeAsync(Guid screenId, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<RotateScreenSecretResponse> RotateSecretAsync(Guid screenId, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenResponse> UpdateMetadataAsync(Guid screenId, UpdateScreenMetadataRequest request, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenHeartbeatResponse> RecordHeartbeatAsync(Guid screenId, RecordScreenHeartbeatRequest request, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<PagedScreensResponse> ListScreensAsync(
                        string? registrationStatus = null,
                        string? presenceStatus = null,
                        string? search = null,
                        int page = 1,
                        int pageSize = 50,
                        CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenResponse> GetScreenAsync(Guid screenId, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenEndpointResponse> GetScreenEndpointAsync(Guid screenId, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ForwardScreenResponse> ForwardRequestAsync(Guid screenId, ForwardScreenRequest request, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenCommandResponse> AcknowledgeCommandAsync(
                        Guid screenId,
                        Guid commandId,
                        AcknowledgeScreenCommandRequest request,
                        CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenCommandResponse> GetCommandStatusAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                /// <inheritdoc />
                public Task<ScreenAssetResponse> GetScreenAssetAsync(Guid screenId, Guid imageId, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
        }
}

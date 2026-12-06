namespace ScreenServer.Infrastructure.ScreenManager;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Application.Options;
using ScreenServer.Domain.Entities;

/// <summary>
/// Handles anonymous Screen Manager enrollment and persists the one-time bearer secret atomically.
/// </summary>
/// <remarks>
/// WHY: Screen Manager returns the plaintext <c>scr_&lt;id&gt;.&lt;secret&gt;</c> secret only once on initial enrollment,
/// so the identity file must be persisted durably before subsequent heartbeat/command cycles run.
/// </remarks>
public sealed class ScreenEnrollmentService
{
        private readonly IScreenIdentityStore _identityStore;
        private readonly IScreenManagerClient _screenManagerClient;
        private readonly IOptions<ScreenServerOptions> _options;
        private readonly ILogger<ScreenEnrollmentService> _logger;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenEnrollmentService"/>.
        /// </summary>
        /// <param name="identityStore">Atomic Screen Manager identity store.</param>
        /// <param name="screenManagerClient">Screen Manager SDK client.</param>
        /// <param name="options">Screen Server configuration options.</param>
        /// <param name="logger">Structured logger.</param>
        public ScreenEnrollmentService(
                IScreenIdentityStore identityStore,
                IScreenManagerClient screenManagerClient,
                IOptions<ScreenServerOptions> options,
                ILogger<ScreenEnrollmentService> logger)
        {
                ArgumentNullException.ThrowIfNull(argument: identityStore);
                ArgumentNullException.ThrowIfNull(argument: screenManagerClient);
                ArgumentNullException.ThrowIfNull(argument: options);
                ArgumentNullException.ThrowIfNull(argument: logger);

                this._identityStore = identityStore;
                this._screenManagerClient = screenManagerClient;
                this._options = options;
                this._logger = logger;
        }

        /// <summary>
        /// Returns the existing persisted identity, or enrolls anonymously on first boot.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The enrolled identity with secret if available; otherwise null.</returns>
        public async Task<ScreenManagerIdentity?> EnsureEnrolledAsync(CancellationToken cancellationToken)
        {
                // Reuse existing persisted credentials across restarts so the screen does not re-enroll as a duplicate node.
                ScreenManagerIdentity? existing = await this._identityStore.LoadAsync(cancellationToken: cancellationToken);

                if (existing is not null)
                {
                        return existing;
                }

                // Leave LocalIpAddress and ReachableBaseUrl null on initial enrollment; ScreenManagerService infers caller IP from HTTP/heartbeats.
                EnrollScreenRequest enrollRequest = new(
                        NodeId: this._options.Value.NodeId,
                        MacAddress: this._options.Value.MacAddress,
                        Name: this._options.Value.ScreenName,
                        Location: this._options.Value.Location,
                        LocalIpAddress: null,
                        ReachableBaseUrl: null,
                        Specs: null);

                EnrollScreenResponse enrolled = await this._screenManagerClient.EnrollAsync(
                        request: enrollRequest,
                        cancellationToken: cancellationToken);

                // ScreenManagerService returns the bearer secret ONLY on the very first enrollment; re-enrolling returns null.
                if (string.IsNullOrWhiteSpace(value: enrolled.Secret))
                {
                        this._logger.LogWarning(
                                message: "Screen {ScreenId} already enrolled without a local secret; rotate secret in Screen Manager to reconnect.",
                                enrolled.ScreenId);
                        return null;
                }

                ScreenManagerIdentity created = new(
                        ScreenId: enrolled.ScreenId,
                        NodeId: enrolled.NodeId,
                        Secret: enrolled.Secret,
                        RegistrationStatus: enrolled.RegistrationStatus);

                await this._identityStore.SaveAsync(identity: created, cancellationToken: cancellationToken);
                return created;
        }

        /// <summary>
        /// Updates the persisted registration status to <c>Approved</c> once heartbeats succeed.
        /// </summary>
        /// <param name="identity">Current identity.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task representing the asynchronous update.</returns>
        public async Task MarkApprovedIfNeededAsync(ScreenManagerIdentity identity, CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(argument: identity);

                // Only write to disk on transition to Approved so heartbeats do not cause unnecessary file writes.
                if (!string.Equals(a: identity.RegistrationStatus, b: "Approved", comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                        await this._identityStore.SaveAsync(
                                identity: identity with { RegistrationStatus = "Approved" },
                                cancellationToken: cancellationToken);
                }
        }
}


using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Enums;
using ScreenManagerService.Domain.ValueObjects;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Handles idempotent screen enrollment and initial one-time secret issuance.
/// </summary>
/// <remarks>
/// Non-standard anonymous enrollment with optimistic race recovery: Screens self-enroll anonymously by <c>NodeId</c> or normalized MAC address,
/// receive a plaintext 256-bit secret exactly once on initial creation, and handle concurrent duplicate inserts by catching unique-index conflicts
/// in <see cref="IScreenRepository.TryAddAsync"/> and returning the winning record without exposing a secret.
/// <para>
/// What we gain (Pros): Plug-and-play exhibition provisioning with safe startup retries and zero secret leakage to unauthenticated callers replaying an existing <c>NodeId</c>/<c>MacAddress</c>.
/// What we lose (Cons): If a newly enrolled screen crashes before persisting its initial secret, an administrator must rotate the secret via <see cref="RotateScreenSecretCommandHandler"/>.
/// </para>
/// </remarks>
public sealed class EnrollScreenCommandHandler : IEnrollScreenCommandHandler
{
        /// <summary>Repository used to look up existing screens and atomically insert new pending enrollments.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Cryptographic secret generator and SHA-256 hasher for one-time screen credentials.</summary>
        private readonly IScreenSecretHasher _secretHasher;

        /// <summary>Clock abstraction supplying deterministic UTC timestamps for enrollment creation and updates.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="EnrollScreenCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository for querying and adding <see cref="Screen"/> records.</param>
        /// <param name="secretHasher">Hasher used to generate and hash initial screen secrets.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        public EnrollScreenCommandHandler(
                IScreenRepository screenRepository,
                IScreenSecretHasher secretHasher,
                TimeProvider timeProvider)
        {
                this._screenRepository = screenRepository;
                this._secretHasher = secretHasher;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Enrolls a screen idempotently by <c>NodeId</c> or <c>MacAddress</c>, issuing a plaintext secret only on first registration.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Normalize the optional MAC address and validate optional hardware <see cref="ScreenSpecs"/> before touching persistence.
        /// 2. Look up an existing screen by trimmed <c>NodeId</c> or canonical MAC address; if found, delegate to <see cref="HandleExistingScreenAsync"/>.
        /// 3. Otherwise generate a fresh 256-bit secret, hash it, construct a <see cref="ScreenRegistrationStatus.Pending"/> aggregate, and attempt <see cref="IScreenRepository.TryAddAsync"/>.
        /// 4. If a concurrent request won the database unique constraint race (<see langword="false"/>), re-read the winning record and return an idempotent response with <c>Secret = null</c>.
        /// </remarks>
        /// <param name="command">The enrollment payload containing node identity, optional MAC address, display metadata, and specs.</param>
        /// <param name="cancellationToken">A token to cancel database operations.</param>
        /// <returns>A <see cref="ScreenEnrollmentOutcomeDto"/> containing the screen ID, status, and a one-time secret when <c>IsNewRegistration</c> is <see langword="true"/>.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown when <c>MacAddress</c>, <c>NodeId</c>, <c>Specs</c>, or metadata strings violate domain validation rules.</exception>
        /// <exception cref="InvalidOperationException">Thrown if a concurrent unique-index insert race occurred yet the winning record could not be re-read.</exception>
        public async Task<ScreenEnrollmentOutcomeDto> HandleAsync(
                EnrollScreenRequest command,
                CancellationToken cancellationToken = default)
        {
                DateTimeOffset utcNow = this._timeProvider.GetUtcNow();

                // Fail-fast step 1: Normalize optional MAC address to canonical uppercase colon-delimited format before touching persistence.
                string? normalizedMac = string.IsNullOrWhiteSpace(value: command.MacAddress)
                        ? null
                        : MacAddress.Parse(rawMac: command.MacAddress).Value;

                // Fail-fast step 2: Validate optional hardware specs early so malformed inputs reject before any DB lookup or secret generation.
                ScreenSpecs? specs = command.Specs is null
                        ? null
                        : new ScreenSpecs(
                                resolutionWidth: command.Specs.ResolutionWidth,
                                resolutionHeight: command.Specs.ResolutionHeight,
                                orientation: command.Specs.Orientation,
                                osInfo: command.Specs.OsInfo,
                                appVersion: command.Specs.AppVersion,
                                metadataJson: command.Specs.MetadataJson);

                // Match on either NodeId or normalized MAC so a screen changing one attribute does not create duplicate registrations.
                Screen? existing = await this._screenRepository.FindByNodeOrMacAsync(
                        nodeId: command.NodeId.Trim(),
                        normalizedMac: normalizedMac,
                        cancellationToken: cancellationToken);

                if (existing is not null)
                {
                        return await this.HandleExistingScreenAsync(
                                existing: existing,
                                normalizedMac: normalizedMac,
                                command: command,
                                specs: specs,
                                utcNow: utcNow,
                                cancellationToken: cancellationToken);
                }

                // Generate and hash a fresh 256-bit secret; plaintext is returned once on creation and never stored.
                string plaintextSecret = this._secretHasher.GenerateSecret();
                string secretHash = this._secretHasher.HashSecret(plaintextSecret: plaintextSecret);

                Screen candidate = Screen.CreatePending(
                        screenId: Guid.NewGuid(),
                        nodeId: command.NodeId,
                        macAddress: normalizedMac,
                        name: command.Name,
                        location: command.Location,
                        localIpAddress: command.LocalIpAddress,
                        reachableBaseUrl: command.ReachableBaseUrl,
                        specs: specs,
                        secretHash: secretHash,
                        utcNow: utcNow);

                // Rely on SQL unique constraints (catching 2601/2627 in TryAddAsync) rather than pessimistic distributed locks.
                bool inserted = await this._screenRepository.TryAddAsync(screen: candidate, cancellationToken: cancellationToken);
                if (inserted)
                {
                        return new ScreenEnrollmentOutcomeDto(
                                ScreenId: candidate.ScreenId,
                                NodeId: candidate.NodeId,
                                RegistrationStatus: candidate.RegistrationStatus.ToString(),
                                Secret: plaintextSecret,
                                IsNewRegistration: true);
                }

                // A concurrent enrollment won the unique index race; re-read and return idempotently without leaking a secret.
                Screen? winner = await this._screenRepository.FindByNodeOrMacAsync(
                        nodeId: command.NodeId.Trim(),
                        normalizedMac: normalizedMac,
                        cancellationToken: cancellationToken);

                return winner is not null
                        ? ToExistingOutcome(entity: winner)
                        : throw new InvalidOperationException(message: "Concurrent enrollment failed without a persisted record.");
        }

        /// <summary>
        /// Refreshes metadata on an existing <see cref="ScreenRegistrationStatus.Pending"/> screen and returns an
        /// idempotent outcome without re-issuing or modifying its secret.
        /// </summary>
        /// <param name="existing">The previously enrolled <see cref="Screen"/> matched by node ID or MAC address.</param>
        /// <param name="normalizedMac">The canonicalized MAC address from the incoming request, if provided.</param>
        /// <param name="command">The incoming enrollment request.</param>
        /// <param name="specs">Validated domain specs from the incoming request, if provided.</param>
        /// <param name="utcNow">The current UTC timestamp.</param>
        /// <param name="cancellationToken">A token to cancel persistence operations.</param>
        /// <returns>An existing-registration <see cref="ScreenEnrollmentOutcomeDto"/> with <c>Secret = null</c>.</returns>
        private async Task<ScreenEnrollmentOutcomeDto> HandleExistingScreenAsync(
                Screen existing,
                string? normalizedMac,
                EnrollScreenRequest command,
                ScreenSpecs? specs,
                DateTimeOffset utcNow,
                CancellationToken cancellationToken)
        {
                // Allow Pending devices to refresh metadata while awaiting admin approval; ignore incoming metadata
                // for Approved/Revoked screens so unauthenticated callers cannot spoof or overwrite trusted screen records.
                if (existing.RegistrationStatus == ScreenRegistrationStatus.Pending)
                {
                        existing.UpdatePendingEnrollment(
                                macAddress: normalizedMac,
                                name: command.Name,
                                location: command.Location,
                                localIpAddress: command.LocalIpAddress,
                                reachableBaseUrl: command.ReachableBaseUrl,
                                specs: specs,
                                utcNow: utcNow);

                        await this._screenRepository.SaveChangesAsync(cancellationToken: cancellationToken);
                }

                // Never reset Approved/Revoked status or re-expose secrets on anonymous retries.
                return ToExistingOutcome(entity: existing);
        }

        /// <summary>
        /// Maps an already-enrolled <see cref="Screen"/> to an idempotent <see cref="ScreenEnrollmentOutcomeDto"/>
        /// with <c>Secret = null</c> and <c>IsNewRegistration = false</c>.
        /// </summary>
        /// <param name="entity">The existing screen aggregate.</param>
        /// <returns>A secret-free <see cref="ScreenEnrollmentOutcomeDto"/>.</returns>
        private static ScreenEnrollmentOutcomeDto ToExistingOutcome(Screen entity)
        {
                return new ScreenEnrollmentOutcomeDto(
                        ScreenId: entity.ScreenId,
                        NodeId: entity.NodeId,
                        RegistrationStatus: entity.RegistrationStatus.ToString(),
                        Secret: null,
                        IsNewRegistration: false);
        }
}


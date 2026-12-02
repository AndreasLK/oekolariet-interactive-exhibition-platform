using ScreenManagerService.Application.Interfaces;
using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Application.Interfaces.Repositories;
using ScreenManagerService.Domain.Entities;
using ScreenManagerService.Domain.Exceptions;
using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.CommandHandlers;

/// <summary>
/// Handles bearer secret rotation for an existing screen.
/// </summary>
/// <remarks>
/// Non-standard single-slot secret rotation: Overwrites the screen's single <see cref="Screen.SecretHash"/> immediately rather than maintaining overlapping primary/secondary keys.
/// <para>
/// What we gain (Pros): Simple schema and immediate invalidation of compromised or lost screen tokens with zero grace-window ambiguity.
/// What we lose (Cons): Rotation requires re-provisioning the physical kiosk or updating its stored token immediately because the previous secret stops authenticating as soon as this command commits.
/// </para>
/// </remarks>
public sealed class RotateScreenSecretCommandHandler : IRotateScreenSecretCommandHandler
{
        /// <summary>Repository used to load and persist the target <see cref="Screen"/> aggregate.</summary>
        private readonly IScreenRepository _screenRepository;

        /// <summary>Cryptographic secret generator and SHA-256 hasher.</summary>
        private readonly IScreenSecretHasher _secretHasher;

        /// <summary>Clock abstraction supplying the UTC rotation timestamp.</summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of <see cref="RotateScreenSecretCommandHandler"/>.
        /// </summary>
        /// <param name="screenRepository">Repository for loading and saving <see cref="Screen"/> entities.</param>
        /// <param name="secretHasher">Hasher used to generate and hash replacement secrets.</param>
        /// <param name="timeProvider">Clock abstraction supplying UTC timestamps.</param>
        public RotateScreenSecretCommandHandler(
                IScreenRepository screenRepository,
                IScreenSecretHasher secretHasher,
                TimeProvider timeProvider)
        {
                this._screenRepository = screenRepository;
                this._secretHasher = secretHasher;
                this._timeProvider = timeProvider;
        }

        /// <summary>
        /// Generates a fresh 256-bit secret, replaces the stored hash on the screen, and returns the plaintext secret once.
        /// </summary>
        /// <remarks>
        /// Orchestration flow:
        /// 1. Loads the tracked <see cref="Screen"/> by <c>ScreenId</c> (throws <see cref="ScreenNotFoundException"/> if missing).
        /// 2. Generates a new URL-safe plaintext secret and computes its SHA-256 hex digest.
        /// 3. Replaces <see cref="Screen.SecretHash"/> via <see cref="Screen.RotateSecret"/> without altering <see cref="Screen.RegistrationStatus"/>.
        /// 4. Persists the updated hash and returns the new plaintext secret once in <see cref="ScreenEnrollmentOutcomeDto"/>.
        /// </remarks>
        /// <param name="command">The rotation request identifying the screen whose credential should be replaced.</param>
        /// <param name="cancellationToken">A token to cancel database operations.</param>
        /// <returns>A <see cref="ScreenEnrollmentOutcomeDto"/> containing the new one-time <c>Secret</c> and <c>IsNewRegistration = false</c>.</returns>
        /// <exception cref="ScreenNotFoundException">Thrown when no screen exists with <c>command.ScreenId</c>.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown if the generated secret hash fails domain format validation.</exception>
        public async Task<ScreenEnrollmentOutcomeDto> HandleAsync(
                RotateScreenSecretRequest command,
                CancellationToken cancellationToken = default)
        {
                // Verify the screen exists before generating or rotating credentials.
                Screen screen = await this._screenRepository.FindByIdAsync(screenId: command.ScreenId, cancellationToken: cancellationToken)
                        ?? throw new ScreenNotFoundException(screenId: command.ScreenId);

                // Generate a fresh 256-bit secret and store only its SHA-256 hex digest; plaintext leaves the service only in this response.
                // Rotation intentionally preserves RegistrationStatus so Pending/Revoked screens can be pre-rotated without granting Approved access.
                string plaintextSecret = this._secretHasher.GenerateSecret();
                string newHash = this._secretHasher.HashSecret(plaintextSecret: plaintextSecret);
                screen.RotateSecret(newSecretHash: newHash, utcNow: this._timeProvider.GetUtcNow());

                // Commit the hash replacement before returning the plaintext secret so clients can authenticate immediately.
                await this._screenRepository.SaveChangesAsync(cancellationToken: cancellationToken);

                return new ScreenEnrollmentOutcomeDto(
                        ScreenId: screen.ScreenId,
                        NodeId: screen.NodeId,
                        RegistrationStatus: screen.RegistrationStatus.ToString(),
                        Secret: plaintextSecret,
                        IsNewRegistration: false);
        }
}


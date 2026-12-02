using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles idempotent screen enrollment and initial one-time secret issuance.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-use-case handler interface instead of MediatR <c>IRequestHandler</c>.
/// <para>
/// What we gain (Pros): Explicit endpoint coupling without mediator overhead or runtime handler resolution.
/// What we lose (Cons): Requires maintaining one small interface per command handler.
/// </para>
/// </remarks>
public interface IEnrollScreenCommandHandler
{
        /// <summary>
        /// Enrolls a new screen with a one-time plaintext secret, or idempotently updates/returns an existing enrollment.
        /// </summary>
        /// <param name="command">The enrollment payload containing node ID, optional MAC address, display metadata, and specs.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>A <see cref="ScreenEnrollmentOutcomeDto"/> indicating registration status and optional initial secret.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown when MAC address, node ID, specs, or metadata fields fail domain validation.</exception>
        public Task<ScreenEnrollmentOutcomeDto> HandleAsync(EnrollScreenRequest command, CancellationToken cancellationToken = default);
}


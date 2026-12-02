using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles bearer secret rotation for a registered screen.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-use-case handler interface instead of MediatR <c>IRequestHandler</c>.
/// <para>
/// What we gain (Pros): Explicit compile-time endpoint injection and clear per-operation documentation.
/// What we lose (Cons): Requires an explicit interface and DI binding for each command.
/// </para>
/// </remarks>
public interface IRotateScreenSecretCommandHandler
{
        /// <summary>
        /// Rotates the screen's stored secret hash and returns the new plaintext secret once.
        /// </summary>
        /// <param name="command">The rotation request containing the target screen identifier.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>A <see cref="ScreenEnrollmentOutcomeDto"/> containing the newly issued plaintext secret.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when the target screen does not exist.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown if the generated secret hash fails domain validation.</exception>
        public Task<ScreenEnrollmentOutcomeDto> HandleAsync(RotateScreenSecretRequest command, CancellationToken cancellationToken = default);
}


using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles constant-time validation of a screen bearer token.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-use-case handler interface instead of MediatR <c>IRequestHandler</c>.
/// <para>
/// What we gain (Pros): Direct compile-time injection into the internal <c>/auth/validate</c> endpoint without mediator overhead.
/// What we lose (Cons): One dedicated interface per command handler.
/// </para>
/// </remarks>
public interface IValidateScreenTokenCommandHandler
{
        /// <summary>
        /// Validates a screen bearer token in constant time and verifies <c>Approved</c> registration status.
        /// </summary>
        /// <param name="command">The token validation request containing the raw bearer token.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>A <see cref="ScreenTokenValidationDto"/> indicating token validity and resolved screen identity.</returns>
        public Task<ScreenTokenValidationDto> HandleAsync(ValidateScreenTokenRequest command, CancellationToken cancellationToken = default);
}


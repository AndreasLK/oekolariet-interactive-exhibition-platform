using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles administrative revocation of a registered screen.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-use-case handler interface instead of MediatR <c>IRequestHandler</c>.
/// <para>
/// What we gain (Pros): Direct compile-time endpoint injection without mediator reflection.
/// What we lose (Cons): One small interface file per command handler.
/// </para>
/// </remarks>
public interface IRevokeScreenCommandHandler
{
        /// <summary>
        /// Revokes the specified screen, clearing its active status and offline presence.
        /// </summary>
        /// <param name="command">The revocation request containing the target screen identifier.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>The updated <see cref="ScreenDto"/> reflecting <c>Revoked</c> status.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when the target screen does not exist.</exception>
        public Task<ScreenDto> HandleAsync(RevokeScreenRequest command, CancellationToken cancellationToken = default);
}


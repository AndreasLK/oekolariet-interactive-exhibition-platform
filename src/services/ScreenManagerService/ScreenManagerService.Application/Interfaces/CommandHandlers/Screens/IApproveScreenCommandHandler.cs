using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles administrative approval of a registered screen.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-use-case handler interface instead of MediatR <c>IRequestHandler</c>.
/// <para>
/// What we gain (Pros): Direct DI injection into Minimal API endpoints with compile-time contract checking.
/// What we lose (Cons): Requires an explicit DI registration and interface per command handler.
/// </para>
/// </remarks>
public interface IApproveScreenCommandHandler
{
        /// <summary>
        /// Transitions the specified screen to <c>Approved</c> status and returns its updated projection.
        /// </summary>
        /// <param name="command">The approval request containing the target screen identifier.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>The updated <see cref="ScreenDto"/>.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when the target screen does not exist.</exception>
        public Task<ScreenDto> HandleAsync(ApproveScreenRequest command, CancellationToken cancellationToken = default);
}


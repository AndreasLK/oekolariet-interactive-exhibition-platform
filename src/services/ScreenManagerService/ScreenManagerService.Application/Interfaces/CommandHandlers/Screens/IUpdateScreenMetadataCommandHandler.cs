using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles administrative updates to screen metadata and specifications.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-use-case handler interface instead of MediatR <c>IRequestHandler</c>.
/// <para>
/// What we gain (Pros): Direct compile-time injection into endpoints without mediator indirection.
/// What we lose (Cons): One small interface per command use case.
/// </para>
/// </remarks>
public interface IUpdateScreenMetadataCommandHandler
{
        /// <summary>
        /// Updates editable display metadata, reachable URL, and optional hardware specifications for the specified screen.
        /// </summary>
        /// <param name="command">The metadata update request.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>The updated <see cref="ScreenDto"/> projection.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when the target screen does not exist.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown when metadata fields or specifications fail domain validation.</exception>
        public Task<ScreenDto> HandleAsync(UpdateScreenMetadataRequest command, CancellationToken cancellationToken = default);
}


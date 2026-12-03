using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles explicit acknowledgment of a queued screen command.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Defines dedicated per-use-case handler interfaces (such as <see cref="IAcknowledgeScreenCommandHandler"/>)
/// instead of a generic MediatR <c>IRequestHandler&lt;TRequest, TResponse&gt;</c> pipeline.
/// <para>
/// What we gain (Pros): Direct compile-time endpoint injection, zero reflection/mediator indirection, and explicit XML contracts per operation.
/// What we lose (Cons): Cross-cutting behaviors (validation, logging, metrics) are wired via ASP.NET Core endpoint filters rather than MediatR behaviors.
/// </para>
/// </remarks>
public interface IAcknowledgeScreenCommandHandler
{
        /// <summary>
        /// Records the execution outcome (succeeded or failed) for the specified queued command.
        /// </summary>
        /// <param name="command">The acknowledgment request identifying the screen, command, outcome, and optional result message.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>The updated <see cref="ScreenCommandDto"/>.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when no command matching <c>ScreenId</c> and <c>CommandId</c> exists.</exception>
        public Task<ScreenCommandDto> HandleAsync(AcknowledgeScreenRequest command, CancellationToken cancellationToken = default);
}


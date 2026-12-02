using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles direct or queued request forwarding to an approved screen.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-command interface instead of MediatR <c>IRequestHandler</c>
/// so endpoints bind directly to the command contract and XML documentation.
/// <para>
/// What we gain (Pros): Explicit compile-time dependency wiring and zero mediator reflection overhead.
/// What we lose (Cons): Cross-cutting concerns live in endpoint filters instead of a shared MediatR pipeline.
/// </para>
/// </remarks>
public interface IDispatchScreenRequestCommandHandler
{
        /// <summary>
        /// Dispatches a request directly to an approved, ready screen or enqueues it for off-LAN heartbeat delivery.
        /// </summary>
        /// <param name="command">The dispatch request containing target screen, HTTP method/path/payload, delivery mode, force flag, TTL, and optional asset allowlist.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>A <see cref="ForwardResultDto"/> describing whether delivery occurred via <c>Direct</c> push or <c>Queued</c> persistence.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when the target screen does not exist.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotApprovedException">Thrown when the target screen is not approved.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown when <c>DeliveryMode</c> or queued command fields are invalid.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenBusyException">Thrown when <c>DeliveryMode</c> is <c>DirectOnly</c>, <c>Force</c> is <see langword="false"/>, and the screen is busy.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DirectForwardFailedException">Thrown when <c>DeliveryMode</c> is <c>DirectOnly</c> and direct delivery fails or no reachable URL is set.</exception>
        public Task<ForwardResultDto> HandleAsync(DispatchScreenRequest command, CancellationToken cancellationToken = default);
}


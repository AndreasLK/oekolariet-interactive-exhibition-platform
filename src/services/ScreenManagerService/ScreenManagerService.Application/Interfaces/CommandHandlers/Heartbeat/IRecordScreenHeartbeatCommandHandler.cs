using ScreenManagerService.Facade.Requests;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.CommandHandlers;

/// <summary>
/// Handles high-frequency screen heartbeat updates, inline command acknowledgments, and leased command dispatch.
/// </summary>
/// <remarks>
/// Non-standard CQRS dispatch: Uses a dedicated per-command handler interface instead of MediatR <c>IRequestHandler</c>
/// for the high-frequency heartbeat hot path.
/// <para>
/// What we gain (Pros): Zero mediator dispatch indirection on frequent kiosk pulses and explicit API endpoint contracts.
/// What we lose (Cons): No shared MediatR pipeline behaviors; cross-cutting concerns are handled at the endpoint layer.
/// </para>
/// </remarks>
public interface IRecordScreenHeartbeatCommandHandler
{
        /// <summary>
        /// Records a screen heartbeat, acknowledges any completed commands, and returns newly leased pending commands.
        /// </summary>
        /// <param name="command">The heartbeat request with screen identity, network endpoints, readiness state, optional specs, and acknowledged command IDs.</param>
        /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
        /// <returns>A <see cref="ScreenHeartbeatResultDto"/> containing server UTC time, presence status, readiness echo, and leased commands.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown when provided <c>Specs</c> violate domain validation rules.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when the screen does not exist.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotApprovedException">Thrown when the screen exists but is not approved.</exception>
        public Task<ScreenHeartbeatResultDto> HandleAsync(RecordScreenHeartbeatRequest command, CancellationToken cancellationToken = default);
}


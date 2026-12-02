using ScreenManagerService.Application.Models;

namespace ScreenManagerService.Application.Interfaces.QueryHandlers;

/// <summary>
/// Validates screen asset authorization and opens a live image stream from ContentService.
/// </summary>
/// <remarks>
/// Non-standard CQRS query handler interface: Defines a dedicated per-query interface (<see cref="IStreamScreenAssetQueryHandler"/>)
/// alongside <see cref="ScreenManagerService.Application.Interfaces.Queries.IScreenQueries"/> rather than routing queries through MediatR.
/// <para>
/// What we gain (Pros): Explicit compile-time dependency contracts for authorization-heavy asset streaming without mediator reflection.
/// What we lose (Cons): Query handlers and read-side query services are registered and injected individually.
/// </para>
/// </remarks>
public interface IStreamScreenAssetQueryHandler
{
        /// <summary>
        /// Verifies that <paramref name="screenId"/> is approved and permitted to access <paramref name="imageId"/>,
        /// then returns a live streaming wrapper from ContentService.
        /// </summary>
        /// <param name="screenId">The requesting screen identifier.</param>
        /// <param name="imageId">The requested ContentService image identifier.</param>
        /// <param name="cancellationToken">A token to cancel the operation.</param>
        /// <returns>A disposable <see cref="ProxiedImageStream"/>.</returns>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.DomainValidationException">Thrown when <paramref name="imageId"/> is empty.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotFoundException">Thrown when the screen does not exist.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenNotApprovedException">Thrown when the screen is not approved.</exception>
        /// <exception cref="ScreenManagerService.Domain.Exceptions.ScreenAssetNotAllowedException">Thrown when the requested image is not in the screen's allowlist.</exception>
        public Task<ProxiedImageStream> HandleAsync(
                Guid screenId,
                Guid imageId,
                CancellationToken cancellationToken = default);
}


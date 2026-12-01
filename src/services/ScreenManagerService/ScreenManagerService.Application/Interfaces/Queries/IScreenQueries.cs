using ScreenManagerService.Application.Interfaces.CommandHandlers;
using ScreenManagerService.Facade.Dtos;

namespace ScreenManagerService.Application.Interfaces.Queries;

/// <summary>
/// Read-only query service for listing screens, resolving exact endpoints, and checking command status.
/// </summary>
/// <remarks>
/// Non-standard CQRS read bypass: Read endpoints inject <see cref="IScreenQueries"/> (implemented directly in Infrastructure
/// with <c>AsNoTracking()</c> projections) rather than routing read operations through MediatR or per-query handler classes.
/// <para>
/// What we gain (Pros): Lean no-tracking SQL queries with minimal ceremony and zero mediator/handler boilerplate for straightforward lookups.
/// What we lose (Cons): Read-only queries live behind one cohesive service interface rather than one class per query (unlike authorization-gated <see cref="QueryHandlers.IStreamScreenAssetQueryHandler"/>).
/// </para>
/// </remarks>
public interface IScreenQueries
{
        /// <summary>
        /// Lists registered screens with optional registration status, presence status, and text search filters plus pagination.
        /// </summary>
        /// <param name="registrationStatus">Optional registration status filter (e.g., <c>Pending</c>, <c>Approved</c>, <c>Revoked</c>).</param>
        /// <param name="presenceStatus">Optional effective presence filter (e.g., <c>Online</c>, <c>Offline</c>).</param>
        /// <param name="search">Optional case-insensitive substring filter applied to node ID, name, location, or MAC address.</param>
        /// <param name="page">1-based page index.</param>
        /// <param name="pageSize">Requested number of items per page.</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>A <see cref="PagedDto{T}"/> of <see cref="ScreenDto"/> items with computed effective presence.</returns>
        public Task<PagedDto<ScreenDto>> ListScreensAsync(
                string? registrationStatus,
                string? presenceStatus,
                string? search,
                int page,
                int pageSize,
                CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves full administrative details and effective presence for a single screen.
        /// </summary>
        /// <param name="screenId">The unique screen identifier.</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>The matching <see cref="ScreenDto"/>, or <see langword="null"/> if not found.</returns>
        public Task<ScreenDto?> GetScreenAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves lightweight endpoint and IP resolution details for a screen by its primary identifier.
        /// </summary>
        /// <param name="screenId">The unique screen identifier.</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>The matching <see cref="ScreenEndpointDto"/>, or <see langword="null"/> if not found.</returns>
        public Task<ScreenEndpointDto?> GetScreenEndpointAsync(Guid screenId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves lightweight endpoint and IP resolution details by normalized MAC address.
        /// </summary>
        /// <param name="macAddress">The screen MAC address (normalized before lookup).</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>The matching <see cref="ScreenEndpointDto"/>, or <see langword="null"/> if not found.</returns>
        public Task<ScreenEndpointDto?> GetScreenEndpointByMacAsync(string macAddress, CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves the current lifecycle status and optional result message of a queued command scoped to a screen.
        /// </summary>
        /// <remarks>
        /// Scoped by both <paramref name="screenId"/> and <paramref name="commandId"/> (matching
        /// <see cref="IAcknowledgeScreenCommandHandler"/>) so callers cannot probe commands belonging to another screen.
        /// </remarks>
        /// <param name="screenId">The owning screen identifier.</param>
        /// <param name="commandId">The queued command identifier.</param>
        /// <param name="cancellationToken">A token to cancel the database query.</param>
        /// <returns>The matching <see cref="ScreenCommandDto"/>, or <see langword="null"/> if not found.</returns>
        public Task<ScreenCommandDto?> GetCommandStatusAsync(Guid screenId, Guid commandId, CancellationToken cancellationToken = default);
}


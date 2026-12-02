namespace ScreenManagerService.Sdk.Models.Screens.Responses;

/// <summary>
/// Paginated collection of registered screens returned by <c>GET /api/v1/screens</c>.
/// </summary>
/// <remarks>
/// Non-standard concrete pagination wrapper: Instead of exposing a generic <c>PagedResponse&lt;T&gt;</c> in the SDK,
/// this endpoint uses a dedicated <see cref="PagedScreensResponse"/> record matching the OpenAPI wire schema.
/// What we gain (Pros): Simple deserialization and concise swagger/Refit type names. What we lose (Cons): Dedicated
/// wrapper type per paginated resource instead of a generic SDK container.
/// </remarks>
/// <param name="Items">Screens in the current page (empty when no screens match the applied filters).</param>
/// <param name="Page">1-based page number returned by the server.</param>
/// <param name="PageSize">Maximum number of screens per page applied by the server.</param>
/// <param name="TotalCount">Total number of matching screens across all pages.</param>
public sealed record PagedScreensResponse(
        IReadOnlyList<ScreenResponse> Items,
        int Page,
        int PageSize,
        int TotalCount);


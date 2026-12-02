namespace ScreenManagerService.Facade.Dtos;

/// <summary>
/// Generic paginated result container returned by list queries in the application layer.
/// </summary>
/// <remarks>
/// Non-standard contract separation: Defines a Facade-owned pagination envelope independently of
/// <c>ScreenManagerService.Sdk</c> wire models.
/// <para>
/// What we gain (Pros): Application queries stay decoupled from HTTP serialization attributes and SDK versioning.
/// What we lose (Cons): Requires trivial projection in API endpoints to map into external response records.
/// </para>
/// </remarks>
/// <typeparam name="T">Type of item contained in the current page.</typeparam>
/// <param name="Items">Read-only slice of items for the requested page; empty when no items match or the page is out of range.</param>
/// <param name="Page">1-based page index applied by the query handler (normalized to at least 1).</param>
/// <param name="PageSize">Maximum number of items per page applied by the query handler.</param>
/// <param name="TotalCount">Total number of matching records across all pages (independent of <c>Items.Count</c>).</param>
public sealed record PagedDto<T>(
        IReadOnlyList<T> Items,
        int Page,
        int PageSize,
        int TotalCount);


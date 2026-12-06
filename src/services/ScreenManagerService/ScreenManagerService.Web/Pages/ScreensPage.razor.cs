using ALKsPersonalUI.Core;
using ALKsPersonalUI.Indicators;
using ALKsPersonalUI.Overlays;
using Microsoft.AspNetCore.Components;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenManagerService.Web.Display;

namespace ScreenManagerService.Web.Pages;

/// <summary>
/// Main ScreenManager dashboard displaying registered screens, live presence, and approve/revoke controls.
/// </summary>
/// <remarks>
/// Coordinates <see cref="IScreenManagerClient"/> queries and lifecycle mutations while isolating per-screen busy
/// state and cancelling superseded list fetches so rapid filter switches never render stale results.
/// </remarks>
public sealed partial class ScreensPage : ComponentBase, IDisposable
{
        private const string FILTER_PENDING = "Pending";
        private const string FILTER_APPROVED = "Approved";
        private const string FILTER_REVOKED = "Revoked";
        private const string PRESENCE_ONLINE = "Online";

        /// <summary>
        /// Matches <c>ListScreensEndpoint</c>'s default page size; sufficient for single-page exhibition test rosters.
        /// </summary>
        private const int DEFAULT_PAGE_SIZE = 50;
        private const double STATE_BOX_MIN_HEIGHT_PX = 200;
        private const double STATE_BOX_PADDING_PX = 24;
        private const double STATE_BOX_RADIUS_PX = 12;

        /// <summary>
        /// Currently rendered screen rows for the active status filter.
        /// </summary>
        private readonly List<ScreenResponse> _screens = [];

        /// <summary>
        /// Tracks screens with an in-flight Approve/Revoke call so only the active card disables its buttons.
        /// </summary>
        private readonly HashSet<Guid> _busyScreenIds = [];

        /// <summary>
        /// Cancellation source for the active <c>ListScreensAsync</c> fetch, replaced on every reload.
        /// </summary>
        private CancellationTokenSource? _loadCts;
        private string? _selectedStatusFilter;
        private string? _loadError;
        private int _totalCount;
        private bool _isLoading = true;
        private bool _isDisposed;

        /// <summary>
        /// Gets or sets the typed SDK client configured in <c>Program.cs</c> against <c>ScreenManagerService.Api</c>.
        /// </summary>
        [Inject]
        private IScreenManagerClient ScreenManagerClient { get; set; } = default!;

        /// <summary>
        /// Gets or sets the <c>ALKsPersonalUI</c> toast service backed by <c>MainLayout</c>'s <c>Scaffold</c>.
        /// </summary>
        [Inject]
        private ToastService Toasts { get; set; } = default!;

        /// <inheritdoc />
        protected override Task OnInitializedAsync() => this.LoadScreensAsync();

        /// <inheritdoc />
        public void Dispose()
        {
                if (this._isDisposed)
                {
                        return;
                }

                // Mark disposed before cancelling so in-flight awaits skip post-disposal state updates.
                this._isDisposed = true;
                this._loadCts?.Cancel();
                this._loadCts?.Dispose();
                this._loadCts = null;
        }

        /// <summary>
        /// Reloads the screen roster using the currently selected registration-status filter.
        /// </summary>
        private Task HandleRefreshClickedAsync() => this.LoadScreensAsync();

        /// <summary>
        /// Applies <paramref name="registrationStatus"/> and reloads the screen roster from the API.
        /// </summary>
        /// <param name="registrationStatus">Target status filter, or <see langword="null"/> for all screens.</param>
        private Task HandleFilterSelectedAsync(string? registrationStatus)
        {
                this._selectedStatusFilter = registrationStatus;
                return this.LoadScreensAsync();
        }

        /// <summary>
        /// Approves <paramref name="screen"/> so its <c>scr_</c> bearer token begins authenticating heartbeats.
        /// </summary>
        private Task HandleApproveScreenAsync(ScreenResponse screen) =>
                this.ExecuteScreenActionAsync(
                        screen: screen,
                        action: (id, ct) => this.ScreenManagerClient.ApproveAsync(screenId: id, cancellationToken: ct),
                        successVerb: "Approved",
                        errorOperation: "approve screen");

        /// <summary>
        /// Revokes <paramref name="screen"/>, invalidating its <c>scr_</c> token and marking it offline.
        /// </summary>
        private Task HandleRevokeScreenAsync(ScreenResponse screen) =>
                this.ExecuteScreenActionAsync(
                        screen: screen,
                        action: (id, ct) => this.ScreenManagerClient.RevokeAsync(screenId: id, cancellationToken: ct),
                        successVerb: "Revoked",
                        errorOperation: "revoke screen");

        /// <summary>
        /// Executes an approve/revoke lifecycle mutation with per-row busy locking, toast feedback, and roster reload.
        /// </summary>
        private async Task ExecuteScreenActionAsync(
                ScreenResponse screen,
                Func<Guid, CancellationToken, Task<ScreenResponse>> action,
                string successVerb,
                string errorOperation)
        {
                if (!this._busyScreenIds.Add(item: screen.ScreenId))
                {
                        return;
                }

                try
                {
                        // Pass CancellationToken.None so switching filter pills mid-mutation does not abort the server state change.
                        ScreenResponse updated = await action(arg1: screen.ScreenId, arg2: CancellationToken.None);
                        this.Toasts.ShowSuccess(messageText: $"{successVerb} '{ScreenStatusDisplayMapper.ResolveDisplayTitle(screen: updated)}'.");
                        await this.LoadScreensAsync();
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                        this.Toasts.ShowDanger(messageText: ScreenStatusDisplayMapper.FormatErrorMessage(
                                exception: exception,
                                operationLabel: errorOperation));
                }
                finally
                {
                        this._busyScreenIds.Remove(item: screen.ScreenId);
                }
        }

        /// <summary>
        /// Cancels any previous fetch and loads the current filtered screen page from <see cref="ScreenManagerClient"/>.
        /// </summary>
        private async Task LoadScreensAsync()
        {
                // Cancel and dispose the prior CTS before issuing a new request so slow earlier responses cannot overwrite newer filters.
                this._loadCts?.Cancel();
                this._loadCts?.Dispose();
                this._loadCts = new CancellationTokenSource();
                CancellationToken cancellationToken = this._loadCts.Token;

                this._isLoading = true;
                this._loadError = null;

                try
                {
                        PagedScreensResponse response = await this.ScreenManagerClient.ListScreensAsync(
                                registrationStatus: this._selectedStatusFilter,
                                pageSize: DEFAULT_PAGE_SIZE,
                                cancellationToken: cancellationToken);

                        // Ignore results if a newer filter selection or component disposal superseded this request while awaiting.
                        if (cancellationToken.IsCancellationRequested || this._isDisposed)
                        {
                                return;
                        }

                        this._screens.Clear();
                        this._screens.AddRange(collection: response.Items);
                        this._totalCount = response.TotalCount;
                }
                catch (OperationCanceledException)
                {
                        // Expected when superseded by a newer refresh/filter or component disposal.
                }
                catch (Exception exception)
                {
                        if (!cancellationToken.IsCancellationRequested && !this._isDisposed)
                        {
                                string message = ScreenStatusDisplayMapper.FormatErrorMessage(
                                        exception: exception,
                                        operationLabel: "load screens");
                                this._loadError = message;
                                this.Toasts.ShowDanger(messageText: message);
                        }
                }
                finally
                {
                        if (!cancellationToken.IsCancellationRequested && !this._isDisposed)
                        {
                                this._isLoading = false;
                        }
                }
        }

        /// <summary>
        /// Returns whether <paramref name="screenId"/> currently has an approve/revoke request in flight.
        /// </summary>
        private bool IsScreenBusy(Guid screenId) => this._busyScreenIds.Contains(item: screenId);

        /// <summary>
        /// Counts screens in the loaded slice whose presence status is <c>Online</c>.
        /// </summary>
        private int CountOnlineScreens() =>
                this._screens.Count(predicate: screen => string.Equals(
                        a: screen.PresenceStatus,
                        b: PRESENCE_ONLINE,
                        comparisonType: StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Counts screens in the loaded slice awaiting administrator approval (<c>Pending</c>).
        /// </summary>
        private int CountPendingScreens() =>
                this._screens.Count(predicate: screen => string.Equals(
                        a: screen.RegistrationStatus,
                        b: FILTER_PENDING,
                        comparisonType: StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Returns the active accent variant for the currently selected filter pill.
        /// </summary>
        private Pill.PillVariant ResolveFilterVariant(string? filterValue) =>
                string.Equals(a: this._selectedStatusFilter, b: filterValue, comparisonType: StringComparison.OrdinalIgnoreCase)
                        ? Pill.PillVariant.Accent
                        : Pill.PillVariant.Neutral;

        /// <summary>
        /// Formats the empty-state explanation based on whether a status filter is active.
        /// </summary>
        private string ResolveEmptyStateMessage() =>
                string.IsNullOrWhiteSpace(value: this._selectedStatusFilter)
                        ? "No exhibition screens have enrolled with ScreenManager yet."
                        : $"No screens currently match status '{this._selectedStatusFilter}'.";

        /// <summary>
        /// Builds the centered container modifier shared by loading, error, and empty states.
        /// </summary>
        private UIModifier BuildStateBoxModifier() =>
                UIModifier.New
                        .FillMaxWidth()
                        .MinHeight(px: STATE_BOX_MIN_HEIGHT_PX)
                        .Padding(uniformPx: STATE_BOX_PADDING_PX)
                        .BorderRadius(px: STATE_BOX_RADIUS_PX);
}

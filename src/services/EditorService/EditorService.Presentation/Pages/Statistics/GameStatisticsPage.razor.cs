using ALKsPersonalUI.Overlays;
using EditorService.Sdk.EditLocks.Responses;
using EditorService.Presentation.Components.Statistics;
using EditorService.Sdk.Clients;
using EditorService.Sdk.Errors;
using EditorService.Sdk.SortingGames.Responses;
using EditorService.Sdk.Statistics.Responses;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace EditorService.Presentation.Pages.Statistics
{
        /// <summary>
        /// The first page of a game: how the visitors played it. No lock, so many can look at the same time.
        /// Owns the game, the statistics and the filters. The components below only show data.
        /// </summary>
        public sealed partial class GameStatisticsPage : ComponentBase
        {
                private const int STATUS_NOT_FOUND = 404;
                private const int STATUS_SERVICE_UNAVAILABLE = 503;
                private const int STATUS_LOCKED = 423;

                // Shown to colleagues as "who holds the lock" for the few seconds the delete takes.
                private const string DEVICE_NAME = "Statistik (browser)";
                private const string GAMES_URL = "/games";

                // Numbers and dates are shown the Danish way, e.g. "6/12 2026 kl. 14:30".
                private static readonly CultureInfo DANISH = new(name: "da-DK");

                private SortingGameDetailsResponse? _game;
                private GameStatisticsResponse? _statistics;
                private bool _isLoadingStatistics;
                private string? _statisticsError;
                private bool _isDeleteOpen;
                private bool _isDeleting;

                // The filters. Null in a field means "no limit".
                private StatisticsFilterValues _filter = new(FromUtc: null, ToUtc: null, MinAge: null, MaxAge: null);

                /// <summary>The game, from the address /games/{GameId}.</summary>
                [Parameter]
                public Guid GameId { get; set; }

                /// <summary>Calls EditorService.Api.</summary>
                [Inject]
                private EditorApiClient Api { get; set; } = default!;

                /// <summary>Shows short messages in the corner, e.g. errors from the API.</summary>
                [Inject]
                private ToastService Toasts { get; set; } = default!;

                /// <summary>Changes the page.</summary>
                [Inject]
                private NavigationManager Navigation { get; set; } = default!;

                /// <summary>Which period and which ages the numbers are for, shown under the title.</summary>
                private string PeriodText
                {
                        get
                        {
                                // 1. The period.
                                string period;
                                if (this._filter.FromUtc is null && this._filter.ToUtc is null)
                                {
                                        period = "Hele perioden";
                                }
                                else if (this._filter.ToUtc is null)
                                {
                                        period = $"Fra {FormatTime(time: this._filter.FromUtc!.Value)} til nu";
                                }
                                else if (this._filter.FromUtc is null)
                                {
                                        period = $"Indtil {FormatTime(time: this._filter.ToUtc.Value)}";
                                }
                                else
                                {
                                        period = $"Fra {FormatTime(time: this._filter.FromUtc.Value)} til {FormatTime(time: this._filter.ToUtc.Value)}";
                                }

                                // 2. The ages, if any are chosen.
                                if (this._filter.MinAge is null && this._filter.MaxAge is null)
                                {
                                        return period;
                                }
                                else if (this._filter.MaxAge is null)
                                {
                                        return $"{period} · {this._filter.MinAge} år og op";
                                }
                                else if (this._filter.MinAge is null)
                                {
                                        return $"{period} · op til {this._filter.MaxAge} år";
                                }
                                else
                                {
                                        return $"{period} · {this._filter.MinAge}–{this._filter.MaxAge} år";
                                }
                        }
                }

                /// <summary>
                /// Runs once when the page opens. Loads the game first, then its statistics.
                /// </summary>
                protected override async Task OnInitializedAsync()
                {
                        // 1. The game itself: title, status and when it was last published.
                        await this.LoadGameAsync();
                        if (this._game is null)
                        {
                                return;
                        }

                        // 2. Start with the current version: plays since the game was last published.
                        //    A draft has never been published, so it shows the whole period.
                        this._filter = this._filter with { FromUtc = this._game.PublishedAt };

                        // 3. The numbers from HighscoreService, through EditorService.
                        await this.LoadStatisticsAsync();
                }

                /// <summary>
                /// Loads the game. If it does not exist or cannot be loaded, the employee is sent back to the list.
                /// </summary>
                private async Task LoadGameAsync()
                {
                        try
                        {
                                this._game = await this.Api.GetSortingGameAsync(gameId: this.GameId);
                        }
                        catch (EditorApiException exception) when (exception.StatusCode == STATUS_NOT_FOUND)
                        {
                                this.Toasts.ShowDanger(messageText: "Spillet findes ikke længere.");
                                this.Navigation.NavigateTo(uri: GAMES_URL);
                        }
                        catch (EditorApiException exception)
                        {
                                this.Toasts.ShowDanger(messageText: exception.Message);
                                this.Navigation.NavigateTo(uri: GAMES_URL);
                        }
                        catch (HttpRequestException)
                        {
                                this.Toasts.ShowDanger(messageText: "Kan ikke få forbindelse til Editor API'et. Kører det?");
                                this.Navigation.NavigateTo(uri: GAMES_URL);
                        }
                }

                /// <summary>
                /// Loads the statistics with the chosen filters. If HighscoreService is down,
                /// a message is shown instead, and the rest of the page still works.
                /// </summary>
                private async Task LoadStatisticsAsync()
                {
                        this._isLoadingStatistics = true;
                        this._statisticsError = null;

                        try
                        {
                                this._statistics = await this.Api.GetGameStatisticsAsync(
                                        gameId: this.GameId,
                                        fromUtc: this._filter.FromUtc,
                                        toUtc: this._filter.ToUtc,
                                        minAge: this._filter.MinAge,
                                        maxAge: this._filter.MaxAge);
                        }
                        catch (EditorApiException exception) when (exception.StatusCode == STATUS_SERVICE_UNAVAILABLE)
                        {
                                this._statistics = null;
                                this._statisticsError = "Statistikken kan ikke hentes lige nu. Prøv igen om lidt.";
                        }
                        catch (EditorApiException exception)
                        {
                                this._statistics = null;
                                this._statisticsError = exception.Message;
                        }
                        catch (HttpRequestException)
                        {
                                this._statistics = null;
                                this._statisticsError = "Kan ikke få forbindelse til Editor API'et. Kører det?";
                        }
                        finally
                        {
                                // Always stop the loader, also when something failed.
                                this._isLoadingStatistics = false;
                        }
                }

                /// <summary>Raised by StatisticsFilter. Uses the new filters and loads the statistics again.</summary>
                private async Task HandleFilterAppliedAsync(StatisticsFilterValues filter)
                {
                        this._filter = filter;
                        await this.LoadStatisticsAsync();
                }

                /// <summary>"Slet spil": asks first, because it cannot be undone.</summary>
                private void OpenDelete()
                {
                        this._isDeleteOpen = true;
                }

                /// <summary>"Annuller" in the box.</summary>
                private void CloseDelete()
                {
                        this._isDeleteOpen = false;
                }

                /// <summary>
                /// Deletes the game: takes the lock, deletes, and goes back to the list.
                /// If someone is editing the game, they came first, and nothing is deleted.
                /// </summary>
                private async Task DeleteGameAsync()
                {
                        // 1. Close the box and show that we are working.
                        this._isDeleteOpen = false;
                        this._isDeleting = true;

                        // 2. Take the lock. Someone else has it: they came first, so nothing is deleted.
                        Guid lockToken;
                        try
                        {
                                EditLockResponse editLock = await this.Api.AcquireLockAsync(gameId: this.GameId, deviceName: DEVICE_NAME);
                                lockToken = editLock.LockToken;
                        }
                        catch (EditorApiException exception) when (exception.StatusCode == STATUS_LOCKED)
                        {
                                // The message from the domain says who is editing.
                                this.Toasts.ShowDanger(messageText: exception.Message);
                                this._isDeleting = false;
                                return;
                        }
                        catch (EditorApiException exception)
                        {
                                this.Toasts.ShowDanger(messageText: exception.Message);
                                this._isDeleting = false;
                                return;
                        }
                        catch (HttpRequestException)
                        {
                                this.Toasts.ShowDanger(messageText: "Kan ikke få forbindelse til Editor API'et. Kører det?");
                                this._isDeleting = false;
                                return;
                        }

                        // 3. Delete. The backend removes the highscores first and then the game.
                        try
                        {
                                await this.Api.DeleteGameAsync(gameId: this.GameId, lockToken: lockToken);
                                this.Toasts.ShowSuccess(messageText: $"'{this._game?.Title}' er slettet.");
                                this.Navigation.NavigateTo(uri: GAMES_URL);
                        }
                        catch (EditorApiException exception)
                        {
                                // Nothing was deleted. Give the lock back, so the game is not locked for 15 minutes.
                                await this.ReleaseLockQuietlyAsync(lockToken: lockToken);

                                if (exception.StatusCode == STATUS_SERVICE_UNAVAILABLE)
                                {
                                        this.Toasts.ShowDanger(messageText: "Spillet blev ikke slettet, fordi highscore-listen ikke kan nås. Prøv igen om lidt.");
                                }
                                else
                                {
                                        this.Toasts.ShowDanger(messageText: exception.Message);
                                }
                        }
                        catch (HttpRequestException)
                        {
                                await this.ReleaseLockQuietlyAsync(lockToken: lockToken);
                                this.Toasts.ShowDanger(messageText: "Kan ikke få forbindelse til Editor API'et. Kører det?");
                        }
                        finally
                        {
                                this._isDeleting = false;
                        }
                }

                /// <summary>
                /// Gives the lock back after a failed delete. If even that fails, the lock simply runs out after 15 minutes,
                /// so the error is not shown on top of the one the employee already sees.
                /// </summary>
                private async Task ReleaseLockQuietlyAsync(Guid lockToken)
                {
                        try
                        {
                                await this.Api.ReleaseLockAsync(gameId: this.GameId, lockToken: lockToken);
                        }
                        catch (EditorApiException)
                        {
                                // The lock runs out by itself.
                        }
                        catch (HttpRequestException)
                        {
                                // The lock runs out by itself.
                        }
                }

                /// <summary>A time the Danish way, in local time, e.g. "6/12 2026 kl. 14:30".</summary>
                private static string FormatTime(DateTimeOffset time)
                {
                        return time.ToLocalTime().ToString(format: "d'/'M yyyy 'kl.' HH:mm", formatProvider: DANISH);
                }

                /// <summary>A whole number the Danish way, e.g. "1.234".</summary>
                private static string FormatNumber(double value)
                {
                        return value.ToString(format: "N0", provider: DANISH);
                }

                /// <summary>A percent without decimals, e.g. "40 %".</summary>
                private static string FormatPercent(double percent)
                {
                        return percent.ToString(format: "0", provider: DANISH) + " %";
                }

                /// <summary>Goes back to the list of games.</summary>
                private void GoBack()
                {
                        this.Navigation.NavigateTo(uri: GAMES_URL);
                }

                /// <summary>Opens the game in the editor. The editor takes the lock itself.</summary>
                private void OpenEditor()
                {
                        this.Navigation.NavigateTo(uri: $"/games/{this.GameId}/edit");
                }
        }
}

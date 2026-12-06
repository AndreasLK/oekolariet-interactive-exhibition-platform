using ALKsPersonalUI.Overlays;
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
                private const string GAMES_URL = "/games";

                // Numbers and dates are shown the Danish way, e.g. "6/12 2026 kl. 14:30".
                private static readonly CultureInfo DANISH = new(name: "da-DK");

                private SortingGameDetailsResponse? _game;
                private GameStatisticsResponse? _statistics;
                private bool _isLoadingStatistics;
                private string? _statisticsError;

                // The filters. Null means "no limit".
                private DateTimeOffset? _fromUtc;
                private DateTimeOffset? _toUtc;
                private int? _minAge;
                private int? _maxAge;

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

                /// <summary>Which period the numbers are for, shown under the title.</summary>
                private string PeriodText
                {
                        get
                        {
                                if (this._fromUtc is null)
                                {
                                        return "Viser hele perioden";
                                }
                                else
                                {
                                        string from = this._fromUtc.Value.ToLocalTime().ToString(format: "d'/'M yyyy 'kl.' HH:mm", formatProvider: DANISH);
                                        return $"Viser spil fra {from}";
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
                        this._fromUtc = this._game.PublishedAt;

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
                                        fromUtc: this._fromUtc,
                                        toUtc: this._toUtc,
                                        minAge: this._minAge,
                                        maxAge: this._maxAge);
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

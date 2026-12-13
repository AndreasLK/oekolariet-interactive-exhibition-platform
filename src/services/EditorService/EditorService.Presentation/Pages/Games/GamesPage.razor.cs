using ALKsPersonalUI.Indicators;
using ALKsPersonalUI.Overlays;
using EditorService.Sdk.Clients;
using EditorService.Sdk.Errors;
using EditorService.Sdk.Games.Responses;
using Microsoft.AspNetCore.Components;

namespace EditorService.Presentation.Pages.Games
{
        /// <summary>
        /// Step 2: the list of games. Owns the games, the filter and the loading state,
        /// talks to the API and decides where to go. The components below only show data and send events up.
        /// </summary>
        public sealed partial class GamesPage : ComponentBase
        {
                private const string PUBLISHED_STATUS = "Published";

                private IReadOnlyList<GameResponse> _games = [];
                private GameFilter _filter = GameFilter.All;
                private bool _isLoading = true;
                private bool _isCreating;

                /// <summary>Which games are shown in the list.</summary>
                private enum GameFilter
                {
                        All,
                        Drafts,
                        Published
                }

                /// <summary>Calls EditorService.Api.</summary>
                [Inject]
                private EditorApiClient Api { get; set; } = default!;

                /// <summary>Shows short messages in the corner, e.g. errors from the API.</summary>
                [Inject]
                private ToastService Toasts { get; set; } = default!;

                /// <summary>Changes the page.</summary>
                [Inject]
                private NavigationManager Navigation { get; set; } = default!;

                /// <summary>The games that match the chosen filter. This is what goes DOWN to GameList.</summary>
                private IReadOnlyList<GameResponse> FilteredGames => this._filter switch
                {
                        GameFilter.Drafts => this._games.Where(predicate: game => game.Status != PUBLISHED_STATUS).ToList(),
                        GameFilter.Published => this._games.Where(predicate: game => game.Status == PUBLISHED_STATUS || game.PublishedAt is not null).ToList(),
                        _ => this._games
                };

                /// <summary>The text shown when the filtered list is empty.</summary>
                private string EmptyText => this._filter switch
                {
                        GameFilter.Drafts => "Der er ingen kladder.",
                        GameFilter.Published => "Der er ingen publicerede spil endnu.",
                        _ => "Der er ingen spil endnu. Opret det første ovenfor."
                };

                /// <summary>
                /// Runs once when the page opens. Loads the games from the API.
                /// </summary>
                protected override async Task OnInitializedAsync()
                {
                        await this.LoadGamesAsync();
                }

                /// <summary>
                /// Loads all games. Shows a message if the API answers with an error or cannot be reached.
                /// </summary>
                private async Task LoadGamesAsync()
                {
                        this._isLoading = true;

                        try
                        {
                                this._games = await this.Api.GetGamesAsync();
                        }
                        catch (EditorApiException exception)
                        {
                                // The API answered with an error, e.g. 500.
                                this.Toasts.ShowDanger(messageText: exception.Message);
                        }
                        catch (HttpRequestException)
                        {
                                // The API did not answer at all, e.g. it is not started or CORS blocks it.
                                this.Toasts.ShowDanger(messageText: "Kan ikke få forbindelse til Editor API'et. Kører det?");
                        }
                        finally
                        {
                                // Always stop the loader, also when something failed.
                                this._isLoading = false;
                        }
                }

                /// <summary>
                /// Raised by CreateGameForm. Creates a new sorting game and opens it in the editor.
                /// </summary>
                /// <param name="title">The title the employee typed.</param>
                private async Task HandleCreateAsync(string title)
                {
                        // 1. A game needs a title. The domain checks it too, but this gives a faster answer.
                        if (string.IsNullOrWhiteSpace(value: title))
                        {
                                this.Toasts.ShowDanger(messageText: "Skriv en titel først.");
                                return;
                        }

                        this._isCreating = true;

                        try
                        {
                                // 2. Create the game in the API.
                                GameResponse game = await this.Api.CreateSortingGameAsync(title: title);

                                // 3. Tell the employee, and open the new game in the editor.
                                this.Toasts.ShowSuccess(messageText: $"'{game.Title}' er oprettet.");
                                this.OpenGame(gameId: game.Id);
                        }
                        catch (EditorApiException exception)
                        {
                                // E.g. 400 when the title is too long. The message comes from the domain.
                                this.Toasts.ShowDanger(messageText: exception.Message);
                        }
                        catch (HttpRequestException)
                        {
                                this.Toasts.ShowDanger(messageText: "Kan ikke få forbindelse til Editor API'et. Kører det?");
                        }
                        finally
                        {
                                this._isCreating = false;
                        }
                }

                /// <summary>Changes which games are shown.</summary>
                private void SetFilter(GameFilter filter)
                {
                        this._filter = filter;
                }

                /// <summary>The chosen filter is highlighted, the others are neutral.</summary>
                private Pill.PillVariant FilterVariant(GameFilter filter)
                {
                        if (filter == this._filter)
                        {
                                return Pill.PillVariant.Accent;
                        }

                        return Pill.PillVariant.Neutral;
                }

                /// <summary>Raised by GameList. Opens a game in the editor.</summary>
                private void OpenGame(Guid gameId)
                {
                        this.Navigation.NavigateTo(uri: $"/games/{gameId}");
                }

                /// <summary>Goes back to step 1.</summary>
                private void GoBack()
                {
                        this.Navigation.NavigateTo(uri: "/");
                }
        }
}

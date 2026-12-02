using Microsoft.AspNetCore.Components;

namespace EditorService.Presentation.Pages.ActivityChoice
{
        /// <summary>
        /// The front page of the editor: "Hvad vil du lave i dag?".
        /// Shows one card per activity and decides where each card leads.
        /// </summary>
        public sealed partial class ActivityChoicePage : ComponentBase
        {
                // One color per activity, the same as in the mockup: green for games, blue for quizzes, forest green for fact boxes.
                private const string GAMES_COLOR = "#2E7D32";
                private const string QUIZ_COLOR = "#2563EB";
                private const string FACT_BOX_COLOR = "#1E4634";

                /// <summary>Changes the page.</summary>
                [Inject]
                private NavigationManager Navigation { get; set; } = default!;

                /// <summary>
                /// Raised by the "Spil" card. Opens the list of games.
                /// </summary>
                private void OpenGames()
                {
                        this.Navigation.NavigateTo(uri: "/games");
                }
        }
}

using ALKsPersonalUI.Json;
using ContentService.Sdk.Clients;
using EditorService.Sdk.Clients;
using EditorService.Sdk.Errors;
using EditorService.Sdk.Games.Responses;
using Microsoft.AspNetCore.Components;

namespace EditorService.Presentation.Pages.Preview
{
        /// <summary>
        /// Shows a game exactly as a screen will: the same screen document and the same ALKsPersonalUI renderer.
        /// The buttons work, so the whole flow can be tried. Only saving a score and the real highscore list are left out.
        /// </summary>
        public sealed partial class GamePreviewPage : ComponentBase
        {
                // A screen's image reference is "picture.{node}.{guid}". Only the guid is needed to find the image in ContentService.
                private const string PICTURE_PREFIX = "picture.";
                private const char REFERENCE_SEPARATOR = '.';
                private const int REFERENCE_PART_COUNT = 3;
                private const int IMAGE_ID_PART = 2;

                // Example rows, so the highscore list is not empty. Same fields as the ones ScreenServer sends.
                private static readonly IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object?>>> SAMPLE_DATA =
                        new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object?>>>
                        {
                                ["leaderboard"] =
                                [
                                        new Dictionary<string, object?> { ["rank"] = 1, ["name"] = "Sofie", ["age"] = 11, ["score"] = 140 },
                                        new Dictionary<string, object?> { ["rank"] = 2, ["name"] = "Malik", ["age"] = 10, ["score"] = 120 },
                                        new Dictionary<string, object?> { ["rank"] = 3, ["name"] = "Ida", ["age"] = 12, ["score"] = 90 }
                                ]
                        };

                /// <summary>Gets or sets the game to preview. Comes from the address.</summary>
                [Parameter]
                public Guid GameId { get; set; }

                [Inject]
                private EditorApiClient Api { get; set; } = default!;

                [Inject]
                private IContentServiceImageClient ImageClient { get; set; } = default!;

                [Inject]
                private NavigationManager Navigation { get; set; } = default!;

                // The screen document. Null while it is being built.
                private string? _documentJson;
                private string _aspectStyle = PreviewAspectRatioReader.BuildCssVariables(documentJson: null);


                /// <inheritdoc />
                protected override async Task OnParametersSetAsync()
                {
                        try
                        {
                                GamePreviewResponse preview = await this.Api.GetGamePreviewAsync(gameId: this.GameId);
                                this._documentJson = preview.DocumentJson;
                                this._aspectStyle = PreviewAspectRatioReader.BuildCssVariables(documentJson: this._documentJson);
                        }
                        catch (EditorApiException)
                        {
                                // The game does not exist (404) or could not be built: back to the editor.
                                this.GoBack();
                        }
                        catch (HttpRequestException)
                        {
                                // The Api cannot be reached: back to the editor.
                                this.GoBack();
                        }
                }


                /// <summary>
                /// Turns a screen's image reference into ContentService's address for the image, the same image the stage shows.
                /// </summary>
                private string ResolveImage(string reference)
                {
                        if (!reference.StartsWith(value: PICTURE_PREFIX, comparisonType: StringComparison.OrdinalIgnoreCase))
                        {
                                return reference;
                        }

                        string[] parts = reference.Split(separator: REFERENCE_SEPARATOR);

                        if (parts.Length != REFERENCE_PART_COUNT || !Guid.TryParse(input: parts[IMAGE_ID_PART], result: out Guid imageId))
                        {
                                return reference;
                        }

                        return this.ImageClient.GetImageContentUri(imageId: imageId).ToString();
                }


                /// <summary>
                /// The screen would save the score or fetch the highscore here. The preview never saves anything, so it does nothing.
                /// </summary>
                private Task IgnoreHostCommandAsync(JsonUiHostCommand command)
                {
                        return Task.CompletedTask;
                }


                private void GoBack()
                {
                        this.Navigation.NavigateTo(uri: $"/games/{this.GameId}/edit");
                }
        }
}

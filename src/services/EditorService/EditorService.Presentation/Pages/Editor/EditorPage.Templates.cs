using ContentService.Sdk.Models;

namespace EditorService.Presentation.Pages.Editor
{
        /// <summary>
        /// The editor page: the template, i.e. the stage's look. The templates live in ContentService;
        /// the editor only saves the chosen template's id.
        /// </summary>
        public sealed partial class EditorPage
        {
                // Is ContentService's template picker open?
                private bool _isTemplatePickerOpen;

                /// <summary>"Vælg skabelon…" was clicked in the side panel.</summary>
                private void OpenTemplatePicker()
                {
                        this._isTemplatePickerOpen = true;
                }

                /// <summary>The picker opened or closed itself, e.g. on Escape or after a choice.</summary>
                private void HandleTemplatePickerOpenChanged(bool isOpen)
                {
                        this._isTemplatePickerOpen = isOpen;
                }

                /// <summary>
                /// A template was chosen in the picker: save it.
                /// RunChangeAsync handles the lock and errors, and loads the game again, so the panel shows the new name.
                /// </summary>
                /// <param name="template">The template from ContentService.</param>
                private async Task HandleTemplateSelectedAsync(ContentTemplateResponse template)
                {
                        this._isTemplatePickerOpen = false;

                        await this.RunChangeAsync(change: lockToken => this.Api.UpdateGameTemplateAsync(
                                gameId: this.GameId, lockToken: lockToken, templateId: template.Id));
                }
        }
}

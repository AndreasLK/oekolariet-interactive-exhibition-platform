using EditorService.Sdk.Games.Responses;

namespace EditorService.Presentation.Pages.Editor
{
        /// <summary>
        /// The editor page: publishing the game to exhibition screens.
        /// The dialog chooses the screens; the page publishes, because it holds the lock.
        /// </summary>
        public sealed partial class EditorPage
        {
                // Is the publish dialog open?
                private bool _isPublishOpen;

                // True while the game is being sent, so the button shows a spinner and the dialog cannot close.
                private bool _isPublishing;

                // The outcome for each screen. Null until the first publish in this dialog.
                private List<ScreenPublishResultResponse>? _publishResults;

                /// <summary>"Udgiv spil" was clicked: open the dialog with no old results.</summary>
                private void OpenPublish()
                {
                        this._publishResults = null;
                        this._isPublishOpen = true;
                }

                /// <summary>
                /// Opens the preview: the game exactly as a screen will show it. The editor's changes are already saved,
                /// so the preview always shows the latest version.
                /// </summary>
                private void OpenPreview()
                {
                        this.Navigation.NavigateTo(uri: $"/games/{this.GameId}/preview");
                }

                /// <summary>The dialog was closed with "Luk", "Annuller", Escape or the backdrop.</summary>
                private void ClosePublish()
                {
                        this._isPublishOpen = false;
                }

                /// <summary>
                /// "Udgiv" or "Send igen" in the dialog: publish to the chosen screens without interrupting active visitors.
                /// Uses RunChangeAsync, so the lock, the errors and reloading the game work like every other change.
                /// </summary>
                /// <param name="screenIds">The chosen screens, or one screen for "Send igen".</param>
                private Task HandlePublishAsync(IReadOnlyList<Guid> screenIds)
                {
                        return this.PublishToScreensAsync(screenIds: screenIds, force: false);
                }

                /// <summary>
                /// "Force" in the publish dialog: re-publishes queued screens with <c>force: true</c> so ScreenManager
                /// and ScreenServer push the new UI immediately even if a screen reports an active guest session.
                /// </summary>
                /// <param name="screenIds">The queued screens to force-push.</param>
                private Task HandleForcePublishAsync(IReadOnlyList<Guid> screenIds)
                {
                        return this.PublishToScreensAsync(screenIds: screenIds, force: true);
                }

                /// <summary>
                /// Sends the game to <paramref name="screenIds"/> using the active edit lock and merges the per-screen
                /// outcomes into <see cref="_publishResults"/> so the dialog shows live delivery feedback.
                /// </summary>
                /// <param name="screenIds">Target screens to receive the published game.</param>
                /// <param name="force">True to bypass busy-screen queuing and activate immediately.</param>
                private async Task PublishToScreensAsync(IReadOnlyList<Guid> screenIds, bool force)
                {
                        this._isPublishing = true;

                        try
                        {
                                await this.RunChangeAsync(change: async lockToken =>
                                {
                                        PublishResultResponse result = await this.Api.PublishGameAsync(
                                                gameId: this.GameId,
                                                lockToken: lockToken,
                                                screenIds: screenIds,
                                                force: force);

                                        this.AddPublishResults(results: result.Screens);
                                });
                        }
                        finally
                        {
                                this._isPublishing = false;
                        }
                }

                /// <summary>
                /// Puts the new outcomes into the list. After "Send igen" only that screen's line is replaced,
                /// so the other screens' results stay on the screen.
                /// </summary>
                /// <param name="results">The outcomes from the API.</param>
                private void AddPublishResults(IReadOnlyList<ScreenPublishResultResponse> results)
                {
                        // 1. First publish: the list is simply the results.
                        if (this._publishResults is null)
                        {
                                this._publishResults = results.ToList();
                                return;
                        }

                        // 2. "Send igen": replace the line for the same screen, or add it if it is new.
                        foreach (ScreenPublishResultResponse result in results)
                        {
                                int index = this._publishResults.FindIndex(match: existing => existing.ScreenId == result.ScreenId);

                                if (index >= 0)
                                {
                                        this._publishResults[index] = result;
                                }
                                else
                                {
                                        this._publishResults.Add(item: result);
                                }
                        }
                }
        }
}

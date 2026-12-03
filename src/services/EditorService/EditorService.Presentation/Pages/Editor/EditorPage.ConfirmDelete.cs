namespace EditorService.Presentation.Pages.Editor
{
        /// <summary>
        /// The editor page: the "Are you sure?" box. A delete waits here until the employee answers.
        /// </summary>
        public sealed partial class EditorPage
        {
                // What the employee is about to delete. Null when the confirm box is closed.
                private PendingDelete? _pendingDelete;

                /// <summary>A delete waiting for "Slet" in the confirm box.</summary>
                /// <param name="Title">The question, e.g. "Slet affaldet "banan"?".</param>
                /// <param name="Message">The text under the question.</param>
                /// <param name="DeleteAsync">The delete to run when the employee confirms.</param>
                private sealed record PendingDelete(string Title, string Message, Func<Task> DeleteAsync);
                /// <summary>"Slet" in the confirm box: closes the box, then runs the delete it was holding.</summary>
                private async Task ConfirmDeleteAsync()
                {
                        if (this._pendingDelete is not PendingDelete pending)
                        {
                                return;
                        }

                        // Close the box first, so it is gone while the delete runs.
                        this._pendingDelete = null;
                        await pending.DeleteAsync();
                }

                /// <summary>"Annuller", Escape or the backdrop: forget the delete and close the box.</summary>
                private void CancelDelete()
                {
                        this._pendingDelete = null;
                }
        }
}

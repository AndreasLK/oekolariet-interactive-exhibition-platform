using ContentService.Sdk.Clients;
using EditorService.Sdk.Games;
using EditorService.Sdk.SortingGames.Responses.CategoryItems;
using EditorService.Sdk.SortingGames.Responses.CategoryRecievers;
using EditorService.Sdk.SortingGames.Responses.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace EditorService.Presentation.Components.Editor.Stage
{
        /// <summary>
        /// The stage: shows categories and item areas in percent, and lets the employee drag them.
        /// While dragging, only this component changes (UI state). When the pointer is released,
        /// the change goes UP to the page, which saves it.
        /// </summary>
        public sealed partial class EditorStage : ComponentBase, IAsyncDisposable
        {
                private ElementReference _stageElement;
                private IJSObjectReference? _module;

                // The drag that is going on now, or null.
                private DragState? _drag;

                // What is drawn while dragging, until the page has saved and loaded the game again.
                private Guid? _draftId;
                private PositionResponse? _draftPosition;
                private AreaResponse? _draftArea;

                /// <summary>What can be dragged.</summary>
                private enum DragMode
                {
                        MoveReceiver,
                        MoveArea,
                        ResizeArea
                }

                /// <summary>What is being dragged, and where it started (pointer and values, in percent).</summary>
                private sealed record DragState(Guid Id, DragMode Mode, AreaCorner Corner, StageRect Rect, double StartX, double StartY, PositionResponse? StartPosition, AreaResponse? StartArea);

                /// <summary>Calls stage.js.</summary>
                [Inject]
                private IJSRuntime JS { get; set; } = default!;

                /// <summary>Builds ContentService image URLs for rendering the game's optional background image.</summary>
                [Inject]
                private IContentServiceImageClient ImageClient { get; set; } = default!;

                /// <summary>The categories to show. Comes DOWN from the page.</summary>
                [Parameter, EditorRequired]
                public IReadOnlyList<CategoryReceiverResponse> Receivers { get; set; } = [];

                /// <summary>The items to show. Comes DOWN from the page.</summary>
                [Parameter, EditorRequired]
                public IReadOnlyList<CategoryItemResponse> Items { get; set; } = [];

                /// <summary>The selected id, or null. Comes DOWN from the page.</summary>
                [Parameter]
                public Guid? SelectedId { get; set; }

                /// <summary>A category or an item was clicked. Passed straight UP.</summary>
                [Parameter]
                public EventCallback<Guid> OnSelect { get; set; }

                /// <summary>A category was dragged to a new place. Goes UP with whole percent.</summary>
                [Parameter]
                public EventCallback<(Guid Id, double X, double Y)> OnReceiverMoved { get; set; }

                /// <summary>An item's area was moved or resized. Goes UP with whole percent.</summary>
                [Parameter]
                public EventCallback<(Guid Id, AreaResponse Area)> OnAreaChanged { get; set; }

                /// <summary>The game's title, shown in the top bar. Comes DOWN from the page.</summary>
                [Parameter, EditorRequired]
                public string Title { get; set; } = string.Empty;

                /// <summary>The game duration in seconds, shown in the top bar. Comes DOWN from the page.</summary>
                [Parameter]
                public int DurationSeconds { get; set; }

                /// <summary>The game's screen format, e.g. "Portrait9x16". Comes DOWN from the page.</summary>
                [Parameter]
                public string ScreenFormat { get; set; } = ScreenFormats.LANDSCAPE_16X9;

                /// <summary>Optional ContentService image ID rendered behind the play area.</summary>
                [Parameter]
                public Guid? BackgroundImageId { get; set; }

                // Inline background-image CSS for the play area so full-resolution or animated GIF backgrounds render live on the stage.
                private string? PlayAreaStyle => this.BackgroundImageId is Guid backgroundImageId
                        ? $"background-image: url('{this.ImageClient.GetImageContentUri(imageId: backgroundImageId)}'); background-size: cover; background-position: center; background-repeat: no-repeat;"
                        : null;

                // The CSS class that gives the frame the shape of the screen (see the CSS).
                private string FrameClass
                {
                        get
                        {
                                if (this.ScreenFormat == ScreenFormats.PORTRAIT_9X16)
                                {
                                        return "frame portrait";
                                }

                                if (this.ScreenFormat == ScreenFormats.STANDARD_4X3)
                                {
                                        return "frame standard";
                                }

                                if (this.ScreenFormat == ScreenFormats.SQUARE_1X1)
                                {
                                        return "frame square";
                                }

                                return "frame";
                        }
                }

                /// <summary>Where to draw a category: the dragged position while it is dragged, else the saved one.</summary>
                private PositionResponse PositionFor(CategoryReceiverResponse receiver)
                {
                        if (this._draftId == receiver.Id && this._draftPosition is not null)
                        {
                                return this._draftPosition;
                        }

                        return receiver.Position;
                }

                /// <summary>Where to draw an area: the dragged area while it is dragged, else the saved one.</summary>
                private AreaResponse AreaFor(CategoryItemResponse item)
                {
                        if (this._draftId == item.Id && this._draftArea is not null)
                        {
                                return this._draftArea;
                        }

                        return item.SpawnArea;
                }

                // ---------- Start a drag ----------

                private Task StartMoveReceiverAsync(CategoryReceiverResponse receiver, PointerEventArgs args)
                {
                        return this.StartDragAsync(id: receiver.Id, mode: DragMode.MoveReceiver, corner: AreaCorner.BottomRight, args: args, startPosition: receiver.Position, startArea: null);
                }

                private Task StartMoveAreaAsync(CategoryItemResponse item, PointerEventArgs args)
                {
                        return this.StartDragAsync(id: item.Id, mode: DragMode.MoveArea, corner: AreaCorner.BottomRight, args: args, startPosition: null, startArea: item.SpawnArea);
                }

                private Task StartResizeAreaAsync(CategoryItemResponse item, AreaCorner corner, PointerEventArgs args)
                {
                        return this.StartDragAsync(id: item.Id, mode: DragMode.ResizeArea, corner: corner, args: args, startPosition: null, startArea: item.SpawnArea);
                }

                /// <summary>
                /// Remembers what is dragged and where the pointer started, in percent of the stage.
                /// </summary>
                private async Task StartDragAsync(Guid id, DragMode mode, AreaCorner corner, PointerEventArgs args, PositionResponse? startPosition, AreaResponse? startArea)
                {
                        // 1. Where is the stage on the screen right now? Needed to turn the pointer into percent.
                        StageRect? rect = await this.GetStageRectAsync();
                        if (rect is null)
                        {
                                // JavaScript failed, so we cannot turn the pointer into percent. Do not start the drag.
                                return;
                        }

                        (double startX, double startY) = StageGeometry.ToPercent(rect: rect, clientX: args.ClientX, clientY: args.ClientY);

                        // 2. Remember the drag. Nothing is sent to the API until the pointer is released.
                        this._drag = new DragState(Id: id, Mode: mode, Corner: corner, Rect: rect, StartX: startX, StartY: startY, StartPosition: startPosition, StartArea: startArea);
                        this._draftId = id;
                        this._draftPosition = startPosition;
                        this._draftArea = startArea;
                }

                // ---------- While dragging ----------

                /// <summary>
                /// The pointer moved over the stage. Updates only what is drawn; nothing is saved yet.
                /// </summary>
                private void HandlePointerMove(PointerEventArgs args)
                {
                        if (this._drag is not DragState drag)
                        {
                                return;
                        }

                        // How far the pointer has moved since the drag started, in percent.
                        (double x, double y) = StageGeometry.ToPercent(rect: drag.Rect, clientX: args.ClientX, clientY: args.ClientY);
                        double deltaX = x - drag.StartX;
                        double deltaY = y - drag.StartY;

                        if (drag.Mode == DragMode.MoveReceiver)
                        {
                                this._draftPosition = StageGeometry.MoveReceiver(start: drag.StartPosition!, deltaX: deltaX, deltaY: deltaY);
                                return;
                        }

                        if (drag.Mode == DragMode.MoveArea)
                        {
                                this._draftArea = StageGeometry.MoveArea(start: drag.StartArea!, deltaX: deltaX, deltaY: deltaY);
                                return;
                        }

                        this._draftArea = StageGeometry.ResizeArea(start: drag.StartArea!, corner: drag.Corner, deltaX: deltaX, deltaY: deltaY);
                }

                // ---------- End a drag ----------

                /// <summary>
                /// The pointer was released, or left the stage. Sends the change UP, rounded to whole percent.
                /// </summary>
                private async Task HandlePointerUpAsync(PointerEventArgs args)
                {
                        if (this._drag is not DragState drag)
                        {
                                return;
                        }

                        // Stop the drag first, so a second event (e.g. pointerleave right after pointerup) does nothing.
                        this._drag = null;

                        if (drag.Mode == DragMode.MoveReceiver)
                        {
                                await this.FinishMoveReceiverAsync(drag: drag);
                        }
                        else
                        {
                                await this.FinishAreaAsync(drag: drag);
                        }

                        // The page has saved and loaded the game again, so the saved values are drawn from now on.
                        this._draftId = null;
                        this._draftPosition = null;
                        this._draftArea = null;
                }

                private async Task FinishMoveReceiverAsync(DragState drag)
                {
                        PositionResponse moved = StageGeometry.RoundToWhole(position: this._draftPosition!);
                        PositionResponse start = StageGeometry.RoundToWhole(position: drag.StartPosition!);

                        // Only a click, no real move: nothing to save.
                        if (moved == start)
                        {
                                return;
                        }

                        await this.OnReceiverMoved.InvokeAsync(arg: (drag.Id, moved.X, moved.Y));
                }

                private async Task FinishAreaAsync(DragState drag)
                {
                        AreaResponse changed = StageGeometry.RoundToWhole(area: this._draftArea!);
                        AreaResponse start = StageGeometry.RoundToWhole(area: drag.StartArea!);

                        // Only a click, no real change: nothing to save.
                        if (changed == start)
                        {
                                return;
                        }

                        await this.OnAreaChanged.InvokeAsync(arg: (drag.Id, changed));
                }

                // ---------- JavaScript ----------

                /// <summary>
                /// Asks stage.js where the stage is on the screen. The module is loaded the first time.
                /// Returns null if JavaScript fails, so the drag is simply not started.
                /// </summary>
                private async Task<StageRect?> GetStageRectAsync()
                {
                        try
                        {
                                this._module ??= await this.JS.InvokeAsync<IJSObjectReference>(identifier: "import", args: ["./js/stage.js"]);
                                return await this._module.InvokeAsync<StageRect>(identifier: "getRect", args: [this._stageElement]);
                        }
                        catch (JSException)
                        {
                                // stage.js failed, e.g. the file could not be loaded. Without the stage's position we cannot drag.
                                return null;
                        }
                }

                /// <summary>Releases the JavaScript module when the stage is removed.</summary>
                public async ValueTask DisposeAsync()
                {
                        if (this._module is null)
                        {
                                return;
                        }

                        try
                        {
                                await this._module.DisposeAsync();
                        }
                        catch (JSException)
                        {
                                // The page is closing and the module is already gone. Nothing to do.
                        }
                }
        }
}

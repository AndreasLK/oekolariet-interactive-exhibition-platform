// =============================================================================
// stage.js — Tiny helper that measures where the editor stage sits on screen.
// =============================================================================
//
// WHY DOES THIS FILE EXIST? (And why isn't it written in C#?)
// -----------------------------------------------------------------------------
// In the Editor, when you drag a garbage bin or resize an item spawn area,
// we save its exact position as a percentage (0% to 100%) of the game stage.
//
// Blazor C# knows where your mouse is in browser pixels (args.ClientX, ClientY),
// but pure C# Blazor has NO built-in way to ask the browser:
//   "Where is the stage box right now, and how many pixels wide/tall is it?"
//
// Without those 4 numbers (left, top, width, height), C# would have to guess a
// fixed screen width — which breaks dragging on widescreen or resized windows.
//
// PERFORMANCE NOTE:
// This function is ONLY called ONCE when you press the mouse button down to
// start a drag (see EditorStage.razor.cs -> StartDragAsync).
// While you actually drag the mouse around, ZERO JavaScript runs — 100% of the
// live movement math happens in C# (StageGeometry.cs).
// =============================================================================

// "export function" means C# Blazor can import and call this function by name
// (using: await JS.InvokeAsync("import", "./js/stage.js")).
// The parameter "element" is the HTML <div> of the stage passed from C# (@ref="_stageElement").
export function getRect(element) {
        // Ask the browser for the exact pixel rectangle of the stage <div>
        // relative to the visible browser window (viewport).
        // "const" is like C# "var" for a variable that won't be reassigned.
        const rect = element.getBoundingClientRect();

        // Return a simple plain object with ONLY the 4 numbers C# needs.
        // Blazor automatically deserializes this JSON object into the C# record:
        //   StageRect(double Left, double Top, double Width, double Height)
        return {
                left: rect.left,     // Distance in pixels from the left edge of the browser window
                top: rect.top,       // Distance in pixels from the top edge of the browser window
                width: rect.width,   // Current rendered width of the stage in pixels
                height: rect.height  // Current rendered height of the stage in pixels
        };
}

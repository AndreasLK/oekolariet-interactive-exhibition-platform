using EditorService.Sdk.SortingGames.Responses.Layout;

namespace EditorService.Presentation.Components.Editor.Stage
{
        /// <summary>
        /// The math for dragging on the stage. Pure functions: numbers in, numbers out, no UI.
        /// Everything is in percent of the stage and kept inside 0-100, like the rules in the domain.
        /// </summary>
        public static class StageGeometry
        {
                private const double MIN_PERCENT = 0;
                private const double MAX_PERCENT = 100;

                // The smallest an area can be made, so it can still be seen and grabbed.
                private const double MIN_AREA_SIZE = 5;

                /// <summary>Turns a pointer position on the screen into percent of the stage.</summary>
                public static (double X, double Y) ToPercent(StageRect rect, double clientX, double clientY)
                {
                        double x = (clientX - rect.Left) / rect.Width * MAX_PERCENT;
                        double y = (clientY - rect.Top) / rect.Height * MAX_PERCENT;
                        return (x, y);
                }

                /// <summary>Moves a category's middle, kept on the stage.</summary>
                public static PositionResponse MoveReceiver(PositionResponse start, double deltaX, double deltaY)
                {
                        double x = Math.Clamp(value: start.X + deltaX, min: MIN_PERCENT, max: MAX_PERCENT);
                        double y = Math.Clamp(value: start.Y + deltaY, min: MIN_PERCENT, max: MAX_PERCENT);
                        return new PositionResponse(X: x, Y: y);
                }

                /// <summary>Moves a whole area without changing its size, kept on the stage.</summary>
                public static AreaResponse MoveArea(AreaResponse start, double deltaX, double deltaY)
                {
                        double x = Math.Clamp(value: start.X + deltaX, min: MIN_PERCENT, max: MAX_PERCENT - start.Width);
                        double y = Math.Clamp(value: start.Y + deltaY, min: MIN_PERCENT, max: MAX_PERCENT - start.Height);
                        return new AreaResponse(X: x, Y: y, Width: start.Width, Height: start.Height);
                }

                /// <summary>
                /// Resizes an area by dragging one corner. The corner moves two edges; the opposite edges stay.
                /// </summary>
                public static AreaResponse ResizeArea(AreaResponse start, AreaCorner corner, double deltaX, double deltaY)
                {
                        // 1. Work with the four edges, because a corner moves two of them.
                        double left = start.X;
                        double top = start.Y;
                        double right = start.X + start.Width;
                        double bottom = start.Y + start.Height;

                        bool movesLeftEdge = corner is AreaCorner.TopLeft or AreaCorner.BottomLeft;
                        bool movesTopEdge = corner is AreaCorner.TopLeft or AreaCorner.TopRight;

                        // 2. Move the left or the right edge, kept on the stage and never smaller than the minimum.
                        if (movesLeftEdge)
                        {
                                left = Math.Clamp(value: left + deltaX, min: MIN_PERCENT, max: right - MIN_AREA_SIZE);
                        }
                        else
                        {
                                right = Math.Clamp(value: right + deltaX, min: left + MIN_AREA_SIZE, max: MAX_PERCENT);
                        }

                        // 3. Move the top or the bottom edge in the same way.
                        if (movesTopEdge)
                        {
                                top = Math.Clamp(value: top + deltaY, min: MIN_PERCENT, max: bottom - MIN_AREA_SIZE);
                        }
                        else
                        {
                                bottom = Math.Clamp(value: bottom + deltaY, min: top + MIN_AREA_SIZE, max: MAX_PERCENT);
                        }

                        // 4. Turn the edges back into corner + size.
                        return new AreaResponse(X: left, Y: top, Width: right - left, Height: bottom - top);
                }

                /// <summary>Rounds a position to whole percent before it is saved.</summary>
                public static PositionResponse RoundToWhole(PositionResponse position)
                {
                        return new PositionResponse(X: Math.Round(position.X), Y: Math.Round(position.Y));
                }

                /// <summary>
                /// Rounds an area to whole percent before it is saved. The EDGES are rounded, not the size,
                /// so X + Width is a whole number and can never end past 100 because of rounding.
                /// </summary>
                public static AreaResponse RoundToWhole(AreaResponse area)
                {
                        double left = Math.Round(area.X);
                        double top = Math.Round(area.Y);
                        double right = Math.Round(area.X + area.Width);
                        double bottom = Math.Round(area.Y + area.Height);

                        return new AreaResponse(X: left, Y: top, Width: right - left, Height: bottom - top);
                }
        }
}

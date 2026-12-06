using ALKsPersonalUI.Core;
using Microsoft.AspNetCore.Components;

namespace ScreenManagerService.Web.Layout;

/// <summary>
/// Root layout hosting the <c>ALKsPersonalUI</c> scaffold, top navigation bar, and toast overlay container.
/// </summary>
public sealed partial class MainLayout : LayoutComponentBase
{
        /// <summary>
        /// Uniform outer padding around the centered page column.
        /// </summary>
        private const double SCAFFOLD_PADDING_PX = 24;

        /// <summary>
        /// Maximum width of the main dashboard column so wide monitors stay readable.
        /// </summary>
        private const double CONTENT_MAX_WIDTH_PX = 1280;

        /// <summary>
        /// Builds the layout modifier applied to the root <c>Scaffold</c> container.
        /// </summary>
        /// <returns>An immutable <see cref="UIModifier"/> centering child content horizontally.</returns>
        private UIModifier BuildScaffoldModifier()
        {
                // UIModifier builds an immutable style chain; constructing it in C# keeps Razor markup declarative.
                return UIModifier.New
                        .FillMaxWidth()
                        .AlignItems(alignment: HorizontalAlignment.Center);
        }

        /// <summary>
        /// Builds the layout modifier constraining the main content column width and padding.
        /// </summary>
        /// <returns>An immutable <see cref="UIModifier"/> capping content width at <see cref="CONTENT_MAX_WIDTH_PX"/>.</returns>
        private UIModifier BuildContentColumnModifier() =>
                UIModifier.New
                        .FillMaxWidth()
                        .MaxWidth(px: CONTENT_MAX_WIDTH_PX)
                        .Padding(uniformPx: SCAFFOLD_PADDING_PX);
}

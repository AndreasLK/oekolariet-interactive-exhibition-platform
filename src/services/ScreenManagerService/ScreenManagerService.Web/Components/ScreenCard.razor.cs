using ALKsPersonalUI.Core;
using Microsoft.AspNetCore.Components;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Web.Components;

/// <summary>
/// Presentational card displaying an enrolled screen's status, presence, network metadata, and approve/revoke buttons.
/// </summary>
/// <remarks>
/// Kept decoupled from <c>IScreenManagerClient</c>: mutations bubble up via <see cref="OnApprove"/> and
/// <see cref="OnRevoke"/> so the parent page owns busy tracking, list reloads, and toast notifications.
/// </remarks>
public sealed partial class ScreenCard : ComponentBase
{
        /// <summary>
        /// Inner padding inside each screen card.
        /// </summary>
        private const double CARD_PADDING_PX = 16;

        /// <summary>
        /// Corner radius matching the <c>ALKsPersonalUI</c> surface card style.
        /// </summary>
        private const double CARD_RADIUS_PX = 12;

        /// <summary>
        /// Border width separating adjacent screen cards on dark backgrounds.
        /// </summary>
        private const double CARD_BORDER_THICKNESS_PX = 1;

        /// <summary>
        /// CSS custom property emitted by <c>ALKsPersonalUI</c> <c>Scaffold</c> for surface borders.
        /// </summary>
        private const string CARD_BORDER_COLOR_VAR = "var(--ui-border)";

        /// <summary>
        /// Gets or sets the screen record rendered by this card.
        /// </summary>
        [Parameter, EditorRequired]
        public ScreenResponse Screen { get; set; } = default!;

        /// <summary>
        /// Gets or sets a value indicating whether an approve/revoke mutation is currently in flight for this screen.
        /// </summary>
        [Parameter]
        public bool IsBusy { get; set; }

        /// <summary>
        /// Gets or sets the callback invoked when the operator clicks Approve.
        /// </summary>
        [Parameter]
        public EventCallback<ScreenResponse> OnApprove { get; set; }

        /// <summary>
        /// Gets or sets the callback invoked when the operator clicks Revoke.
        /// </summary>
        [Parameter]
        public EventCallback<ScreenResponse> OnRevoke { get; set; }

        /// <summary>
        /// Forwards the approve click event for the bound <see cref="Screen"/> when no mutation is in flight.
        /// </summary>
        private Task HandleApproveClickedAsync()
        {
                // Guard against rapid double-clicks while the button's disabled DOM attribute is still updating.
                if (this.IsBusy)
                {
                        return Task.CompletedTask;
                }

                return this.OnApprove.InvokeAsync(arg: this.Screen);
        }

        /// <summary>
        /// Forwards the revoke click event for the bound <see cref="Screen"/> when no mutation is in flight.
        /// </summary>
        private Task HandleRevokeClickedAsync()
        {
                if (this.IsBusy)
                {
                        return Task.CompletedTask;
                }

                return this.OnRevoke.InvokeAsync(arg: this.Screen);
        }

        /// <summary>
        /// Builds the bordered surface modifier for the screen card container.
        /// </summary>
        /// <returns>An immutable <see cref="UIModifier"/> styling the card frame.</returns>
        private UIModifier BuildCardModifier() =>
                UIModifier.New
                        .FillMaxWidth()
                        .Padding(uniformPx: CARD_PADDING_PX)
                        .BorderRadius(px: CARD_RADIUS_PX)
                        .Border(thicknessPx: CARD_BORDER_THICKNESS_PX, borderColor: CARD_BORDER_COLOR_VAR);
}

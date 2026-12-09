using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Games.Requests
{
        /// <summary>
        /// The screens the game should be published to.
        /// </summary>
        /// <param name="ScreenIds">The chosen screens.</param>
        /// <param name="Force">
        /// Optional flag indicating whether ScreenManager should force immediate delivery even when a screen reports
        /// an active guest session. Defaults to <see langword="false"/>.
        /// </param>
        public sealed record PublishGameRequest(IReadOnlyList<Guid> ScreenIds, bool Force = false);
}

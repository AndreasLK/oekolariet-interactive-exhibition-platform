using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.Games.Requests
{
        /// <summary>
        /// The screens the game should be published to.
        /// </summary>
        /// <param name="ScreenIds">The chosen screens.</param>
        public sealed record PublishGameRequest(IReadOnlyList<Guid> ScreenIds);
}

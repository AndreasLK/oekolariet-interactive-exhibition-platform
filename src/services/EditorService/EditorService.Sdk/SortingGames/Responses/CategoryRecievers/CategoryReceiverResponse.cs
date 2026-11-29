using EditorService.Sdk.SortingGames.Responses.Layout;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Responses.CategoryRecievers
{
        // CategoryReceiverResponse.cs
        /// <param name="Position">Where the middle of the category is on the screen.</param>
        /// <param name="ScalePercent">The size of the category in percent of the normal size.</param>
        public sealed record CategoryReceiverResponse(Guid Id, string Name, string? Color, Guid? ImageId, PositionResponse Position, int ScalePercent);
}

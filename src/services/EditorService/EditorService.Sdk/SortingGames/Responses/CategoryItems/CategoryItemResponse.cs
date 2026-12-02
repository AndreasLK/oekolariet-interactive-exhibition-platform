using EditorService.Sdk.SortingGames.Responses.Layout;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Sdk.SortingGames.Responses.CategoryItems
{
        // CategoryItemResponse.cs
        /// <param name="ScalePercent">The size of the item in percent of the normal size.</param>
        /// <param name="SpawnArea">The area on the screen where the item appears.</param>
        /// <param name="SpawnRate">How often the item appears.</param>
        public sealed record CategoryItemResponse(Guid Id, string Name, string? Explanation, Guid? ImageId, Guid CategoryReceiverId, int ScalePercent, AreaResponse SpawnArea, SpawnRateResponse SpawnRate);
}

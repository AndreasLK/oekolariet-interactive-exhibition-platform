using EditorService.Facade.Commands.SortingGames.CategoryItems;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryItems
{
        public interface IChangeSpawnAreaCommandHandler
        {
                /// <summary>
                /// Changes the spawn area of an item.
                /// </summary>
                /// <param name="categoryItemId">The item to change.</param>
                /// <param name="scalePercent">The new size of the item in percent of the normal size.</param>
                public Task HandleAsync(ChangeSpawnAreaCommand command, CancellationToken cancellationToken);
        }
}

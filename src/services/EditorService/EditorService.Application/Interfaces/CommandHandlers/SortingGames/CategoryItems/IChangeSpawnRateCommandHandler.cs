using EditorService.Facade.Commands.SortingGames.CategoryItems;
using System;
using System.Collections.Generic;
using System.Text;

namespace EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryItems
{
        public interface IChangeSpawnRateCommandHandler
        {
                /// <summary>
                /// Changes the spawn rate of an item.
                ///
                public Task HandleAsync(ChangeSpawnRateCommand command, CancellationToken cancellationToken);
        }
}

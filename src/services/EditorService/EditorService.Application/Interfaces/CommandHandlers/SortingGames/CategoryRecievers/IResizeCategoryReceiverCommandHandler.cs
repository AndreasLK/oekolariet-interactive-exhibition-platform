using EditorService.Facade.Commands.SortingGames.CategoryRecievers;

namespace EditorService.Application.Interfaces.CommandHandlers.SortingGames.CategoryRecievers
{
        public interface IResizeCategoryReceiverCommandHandler
        {
                /// <summary>
                /// Resizes a category.
                /// </summary>
                /// <param name="categoryReceiverId">The category to resize.</param>
                /// <param name="x">The new horizontal position of the middle of the category, in percent (0-100).</param>
                /// <param name="y">The new vertical position of the middle of the category, in percent (0-100).</param>
                public Task HandleAsync(ResizeCategoryReceiverCommand command, CancellationToken cancellationToken);
        }
}

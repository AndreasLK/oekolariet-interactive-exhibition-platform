using EditorService.Facade.Commands.SortingGames;


namespace EditorService.Application.Interfaces.CommandHandlers.SortingGames
{
        public interface IChangeDurationCommandHandler
        {
                /// <summary>
                /// Changes the duration of a sorting game.
                public Task HandleAsync(ChangeDurationCommand command, CancellationToken cancellationToken);
        }
}

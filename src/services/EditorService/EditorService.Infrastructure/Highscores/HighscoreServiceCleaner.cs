using EditorService.Application.Exceptions;
using EditorService.Application.Interfaces.Highscores;
using HighscoreService.Sdk.Client;
using HighscoreService.Sdk.Exceptions;
using HighscoreService.Sdk;

namespace EditorService.Infrastructure.Highscores
{
        /// <summary>
        /// Removes a game's highscores in HighscoreService, through HighscoreService's SDK.
        /// </summary>
        public sealed class HighscoreServiceCleaner : IHighscoreCleaner
        {
                private readonly IHighscoreServiceClient _highscoreService;

                /// <summary>
                /// Initializes a new instance of the <see cref="HighscoreServiceCleaner"/> class.
                /// </summary>
                /// <param name="highscoreService">The client from HighscoreService's SDK.</param>
                public HighscoreServiceCleaner(IHighscoreServiceClient highscoreService)
                {
                        this._highscoreService = highscoreService;
                }

                /// <inheritdoc/>
                public async Task DeleteForGameAsync(Guid gameId, CancellationToken cancellationToken)
                {
                        try
                        {
                                await this._highscoreService.DeleteByGameIdAsync(gameId: gameId, cancellationToken: cancellationToken);
                        }
                        catch (HighscoreServiceApiException exception)
                        {
                                // HighscoreService answered, but with an error (e.g. 401 until login exists, or 500).
                                // Unlike ScreenManager's SDK, this exception is NOT an HttpRequestException, so it needs its own catch.
                                throw new HighscoresUnavailableException(innerException: exception);
                        }
                        catch (HttpRequestException exception)
                        {
                                // HighscoreService did not answer at all (down, wrong address).
                                throw new HighscoresUnavailableException(innerException: exception);
                        }
                        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
                        {
                                // HighscoreService did not answer in time (HttpClient timeout).
                                throw new HighscoresUnavailableException(innerException: exception);
                        }
                }
        }
}

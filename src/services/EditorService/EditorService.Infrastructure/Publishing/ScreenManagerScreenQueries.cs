using EditorService.Application.Interfaces.Queries.Screens;
using EditorService.Facade.DTOs.Screens;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using EditorService.Application.Exceptions;

namespace EditorService.Infrastructure.Publishing
{
        /// <summary>
        /// Reads the exhibition screens from ScreenManager.
        /// </summary>
        public sealed class ScreenManagerScreenQueries : IScreenQueries
        {
                private const string APPROVED = "Approved";
                private const string ONLINE = "Online";
                private const int PAGE_SIZE = 200;

                private readonly IScreenManagerClient _screenManager;

                /// <summary>
                /// Initializes a new instance of the <see cref="ScreenManagerScreenQueries"/> class.
                /// </summary>
                /// <param name="screenManager">The client from ScreenManager's SDK.</param>
                public ScreenManagerScreenQueries(IScreenManagerClient screenManager)
                {
                        this._screenManager = screenManager;
                }

                /// <inheritdoc/>
                public async Task<IReadOnlyList<ScreenDto>> GetApprovedScreensAsync(CancellationToken cancellationToken)
                {
                        PagedScreensResponse page;
                        try
                        {
                                page = await this._screenManager.ListScreensAsync(
                                        registrationStatus: APPROVED, pageSize: PAGE_SIZE, cancellationToken: cancellationToken);
                        }
                        catch (HttpRequestException exception)
                        {
                                // ScreenManager answered with an error, or did not answer at all.
                                // ScreenManagerApiException is also an HttpRequestException, so both end here.
                                throw new ScreensUnavailableException(innerException: exception);
                        }
                        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
                        {
                                // ScreenManager did not answer in time (HttpClient timeout).
                                throw new ScreensUnavailableException(innerException: exception);
                        }

                        List<ScreenDto> screens = [];
                        foreach (ScreenResponse screen in page.Items)
                        {
                                screens.Add(item: new ScreenDto
                                {
                                        Id = screen.ScreenId,
                                        Name = screen.Name ?? screen.NodeId,
                                        Location = screen.Location,
                                        IsOnline = screen.PresenceStatus == ONLINE,
                                        CanAcceptChanges = screen.CanAcceptChanges,
                                        ResolutionWidth = screen.Specs.ResolutionWidth,
                                        ResolutionHeight = screen.Specs.ResolutionHeight
                                });
                        }

                        return screens;
                }
        }
}

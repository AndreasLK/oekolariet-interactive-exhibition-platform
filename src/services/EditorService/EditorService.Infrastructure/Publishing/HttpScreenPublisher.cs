using System.Net;
using EditorService.Application.Interfaces.Publishing;
using EditorService.Domain.Enums;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Exceptions;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace EditorService.Infrastructure.Publishing
{
        /// <summary>
        /// Sends a game to a screen through ScreenManager over HTTP, and turns ScreenManager's answer into an outcome.
        /// </summary>
        public sealed class HttpScreenPublisher : IScreenPublisher
        {
                private const string COMMAND_TYPE = "UpdateUi";
                private const string TARGET_PATH = "/api/ui";

                // Deliver now if the screen is idle; otherwise ScreenManager queues it until the round is over.
                private const string DELIVERY_MODE = "DirectWithQueueFallback";

                private readonly IScreenManagerClient _screenManager;

                /// <summary>
                /// Initializes a new instance of the <see cref="HttpScreenPublisher"/> class.
                /// </summary>
                /// <param name="screenManager">The client from ScreenManager's SDK.</param>
                public HttpScreenPublisher(IScreenManagerClient screenManager)
                {
                        this._screenManager = screenManager;
                }

                /// <inheritdoc/>
                public async Task<ScreenPublishOutcome> PublishAsync(
                        Guid screenId,
                        string payloadJson,
                        IReadOnlyList<Guid> allowedImageIds,
                        CancellationToken cancellationToken)
                {
                        ForwardScreenRequest request = new(
                                CommandType: COMMAND_TYPE,
                                Method: null,
                                TargetPath: TARGET_PATH,
                                PayloadJson: payloadJson,
                                Headers: null,
                                DeliveryMode: DELIVERY_MODE,
                                TtlSeconds: null,
                                Force: false,
                                AllowedImageIds: allowedImageIds);

                        try
                        {
                                ForwardScreenResponse response = await this._screenManager.ForwardRequestAsync(
                                        screenId: screenId, request: request, cancellationToken: cancellationToken);

                                if (response.DeliveredVia == "Queued")
                                {
                                        return ScreenPublishOutcome.Queued;
                                }

                                return ScreenPublishOutcome.Delivered;
                        }
                        catch (ScreenManagerApiException exception)
                        {
                                // ScreenManager answered with an error: turn its status code into an outcome.
                                return ToOutcome(statusCode: exception.StatusCode);
                        }
                        catch (HttpRequestException)
                        {
                                // ScreenManager did not answer at all.
                                return ScreenPublishOutcome.Failed;
                        }
                        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
                        {
                                // ScreenManager did not answer in time (HttpClient timeout).
                                // Not cancelled by the caller, so we treat the screen as offline.
                                return ScreenPublishOutcome.Offline;
                        }
                }

                private static ScreenPublishOutcome ToOutcome(HttpStatusCode? statusCode)
                {
                        if (statusCode == HttpStatusCode.NotFound)
                        {
                                return ScreenPublishOutcome.NotFound;
                        }

                        if (statusCode == HttpStatusCode.Forbidden)
                        {
                                return ScreenPublishOutcome.NotApproved;
                        }

                        if (statusCode == HttpStatusCode.Conflict)
                        {
                                return ScreenPublishOutcome.Queued;
                        }

                        if (statusCode == HttpStatusCode.ServiceUnavailable || statusCode == HttpStatusCode.BadGateway)
                        {
                                return ScreenPublishOutcome.Offline;
                        }

                        return ScreenPublishOutcome.Failed;
                }
        }
}

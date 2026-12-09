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
        /// <remarks>
        /// ScreenManager first attempts a direct HTTP POST to <see cref="TARGET_PATH"/> on the screen's
        /// <c>ScreenServer.Api</c> instance. If that endpoint path does not match <c>ScreenServer.Api</c>'s route
        /// (<c>/api/screen/package/deploy-direct</c>), the direct call returns <c>404 Not Found</c> and ScreenManager
        /// silently falls back to the asynchronous heartbeat queue (<see cref="ScreenPublishOutcome.Queued"/>) even when
        /// the screen is completely idle.
        /// </remarks>
        public sealed class HttpScreenPublisher : IScreenPublisher
        {
                /// <summary>Command type recognized by <c>ScreenServer</c>'s command processor.</summary>
                private const string COMMAND_TYPE = "UpdateUi";

                /// <summary>
                /// Relative route on <c>ScreenServer.Api</c> that accepts direct UI bundle pushes and returns <c>202 Accepted</c>.
                /// </summary>
                private const string TARGET_PATH = "/api/screen/package/deploy-direct";

                /// <summary>
                /// Relative route on <c>ScreenServer.Api</c> that forces immediate UI activation even during an active guest session.
                /// </summary>
                private const string FORCED_TARGET_PATH = "/api/screen/package/deploy-direct?force=true";

                /// <summary>
                /// Deliver immediately via direct HTTP when the screen is idle and reachable; otherwise fall back to the SQL queue.
                /// </summary>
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
                        CancellationToken cancellationToken,
                        bool force = false)
                {
                        // Pass ?force=true on the direct push URL as well as Force=true on the ScreenManager envelope so
                        // both ScreenManager's busy check and ScreenServer's local guest-session guard are bypassed when forcing.
                        string targetPath = force ? FORCED_TARGET_PATH : TARGET_PATH;

                        ForwardScreenRequest request = new(
                                CommandType: COMMAND_TYPE,
                                Method: "POST",
                                TargetPath: targetPath,
                                PayloadJson: payloadJson,
                                Headers: null,
                                DeliveryMode: DELIVERY_MODE,
                                TtlSeconds: null,
                                Force: force,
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

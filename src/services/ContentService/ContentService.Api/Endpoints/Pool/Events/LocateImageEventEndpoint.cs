using ContentService.Facade.Dtos;
using ContentService.Facade.Interfaces;

namespace ContentService.Api.Endpoints.Pool;

/// <summary>
/// Receives the locate-image event. Only the node that has the image replies.
/// </summary>
internal static class LocateImageEventEndpoint
{
        /// <summary>
        /// Always returns 200 OK, so Dapr does not send the event again when this node does not have the image.
        /// </summary>
        public static async Task<IResult> HandleAsync(
                LocateImageEvent message,
                IImageQueryFacade imageQueryFacade,
                IContentPlatformQueryFacade platformQueryFacade,
                IPoolFacade poolFacade,
                CancellationToken cancellationToken)
        {
                try
                {
                        // Only look in this node's own database, so the event does not start new events.
                        await imageQueryFacade.GetImageMetadataAsync(
                                imageId: message.ImageId,
                                cancellationToken: cancellationToken,
                                storageNodeId: null,
                                allowPeerFallback: false);
                }
                catch (KeyNotFoundException)
                {
                        return Results.Ok();
                }

                StorageHealthDto health = await platformQueryFacade.GetStorageHealthAsync(cancellationToken: cancellationToken);
                await poolFacade.SendLocalOfferReplyAsync(
                        replyToAppId: message.ReplyToAppId,
                        replyTopic: message.ReplyTopic,
                        correlationId: message.CorrelationId,
                        availableBytes: Math.Max(val1: 0L, val2: health.QuotaBytes - health.UsedBytes),
                        cancellationToken: cancellationToken);

                return Results.Ok();
        }
}

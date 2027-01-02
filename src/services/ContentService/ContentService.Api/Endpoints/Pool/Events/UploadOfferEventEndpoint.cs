using ContentService.Facade.Dtos;
using ContentService.Facade.Interfaces;

namespace ContentService.Api.Endpoints.Pool;

/// <summary>
/// Receives the upload-offer event. Only nodes with enough room reply.
/// </summary>
internal static class UploadOfferEventEndpoint
{
        /// <summary>
        /// Always returns 200 OK, so Dapr does not send the event again when this node is full.
        /// </summary>
        public static async Task<IResult> HandleAsync(
                UploadOfferEvent message,
                IContentPlatformQueryFacade platformQueryFacade,
                IPoolFacade poolFacade,
                CancellationToken cancellationToken)
        {
                StorageHealthDto health = await platformQueryFacade.GetStorageHealthAsync(cancellationToken: cancellationToken);
                long remainingBytes = Math.Max(val1: 0L, val2: health.QuotaBytes - health.UsedBytes);

                if (health.Status == StorageHealthStatusDto.FullReadOnly || remainingBytes < message.RequiredBytes)
                {
                        return Results.Ok();
                }

                await poolFacade.SendLocalOfferReplyAsync(
                        replyToAppId: message.ReplyToAppId,
                        replyTopic: message.ReplyTopic,
                        correlationId: message.CorrelationId,
                        availableBytes: remainingBytes,
                        cancellationToken: cancellationToken);

                return Results.Ok();
        }
}

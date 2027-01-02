namespace ContentService.Api.Endpoints.Pool;

/// <summary>Asks all nodes: who has this image?</summary>
internal sealed record LocateImageEvent(Guid CorrelationId, Guid ImageId, string? ReplyToAppId, string? ReplyTopic);

/// <summary>Asks all nodes: who has room for an upload of this size?</summary>
internal sealed record UploadOfferEvent(Guid CorrelationId, long RequiredBytes, string? ReplyToAppId, string? ReplyTopic);

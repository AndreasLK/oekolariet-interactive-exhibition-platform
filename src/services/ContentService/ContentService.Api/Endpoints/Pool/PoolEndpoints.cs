using ContentService.Api.Common;
using ContentService.Api.Endpoints.Pool;
using ContentService.Sdk.Models;

namespace ContentService.Api.Endpoints;

/// <summary>
/// Maps the endpoints the nodes use to find images and free space on each other.
/// </summary>
internal static class PoolEndpoints
{
        private const string LOCATE_IMAGE_TOPIC = "content.pool.locate-image";
        private const string UPLOAD_OFFER_TOPIC = "content.pool.upload-offer";
        private const string POOL_OPENAPI_TAG = "Pool";

        /// <summary>
        /// Maps the Pub/Sub endpoints. WithTopic tells Dapr which topic each endpoint subscribes to.
        /// </summary>
        /// <remarks>
        /// The routes have no API version, because MapSubscribeHandler only supports routes without parameters.
        /// </remarks>
        public static IEndpointRouteBuilder MapPoolEventEndpoints(
                this IEndpointRouteBuilder endpoints,
                IConfiguration configuration)
        {
                ArgumentNullException.ThrowIfNull(endpoints);
                ArgumentNullException.ThrowIfNull(configuration);

                string pubSubName = configuration.GetValue<string>(ApiConstants.CONTENT_STORAGE_PUBSUB_CONFIG_KEY)
                        ?? ApiConstants.DEFAULT_PUBSUB_NAME;

                endpoints.MapPost(pattern: "/pool/events/locate-image", handler: LocateImageEventEndpoint.HandleAsync)
                        .WithTopic(pubsubName: pubSubName, name: LOCATE_IMAGE_TOPIC)
                        .ExcludeFromDescription();

                endpoints.MapPost(pattern: "/pool/events/upload-offer", handler: UploadOfferEventEndpoint.HandleAsync)
                        .WithTopic(pubsubName: pubSubName, name: UPLOAD_OFFER_TOPIC)
                        .ExcludeFromDescription();

                return endpoints;
        }

        /// <summary>
        /// Maps the versioned endpoints that are called directly.
        /// </summary>
        public static IEndpointRouteBuilder MapPoolEndpoints(this IEndpointRouteBuilder endpoints)
        {
                ArgumentNullException.ThrowIfNull(endpoints);

                // Service invocation: the node that has the image sends its reply here.
                endpoints.MapPost(pattern: "/pool/replies/{correlationId:guid}", handler: PoolReplyEndpoint.Handle)
                        .WithTags(POOL_OPENAPI_TAG)
                        .ExcludeFromDescription();

                // Called by the SDK to find a node with room for an upload.
                endpoints.MapPost(pattern: "/pool/upload-offers", handler: RequestUploadOfferEndpoint.HandleAsync)
                        .WithTags(POOL_OPENAPI_TAG)
                        .Produces<ContentPoolNodeOfferResponse>(StatusCodes.Status200OK)
                        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

                return endpoints;
        }
}


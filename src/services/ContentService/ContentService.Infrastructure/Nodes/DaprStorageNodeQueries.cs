using System.Net;
using System.Net.Http.Json;
using ContentService.Application.Models;

namespace ContentService.Infrastructure.Nodes;

/// <summary>
/// Executes read-only peer storage node queries (metadata, batch metadata, image streams, and template reference checks) via Dapr.
/// </summary>
internal sealed class DaprStorageNodeQueries
{
        private const string IMAGES_V1_ROUTE_PREFIX = "api/v1/images";
        private const string BATCH_METADATA_ROUTE = $"{IMAGES_V1_ROUTE_PREFIX}/batch-metadata";
        private const string TEMPLATES_IMAGE_REFERENCES_PREFIX = "api/v1/templates/image-references";
        private const string PREVIEW_STREAM_SUFFIX = "preview";
        private const string CONTENT_STREAM_SUFFIX = "content";
        /// <summary>
        /// Shared Dapr sidecar HTTP request sender.
        /// </summary>
        private readonly DaprNodeRequestSender _requestSender;

        /// <summary>
        /// Initializes a new instance of the <see cref="DaprStorageNodeQueries"/> class.
        /// </summary>
        /// <param name="requestSender">The Dapr sidecar HTTP request sender.</param>
        public DaprStorageNodeQueries(DaprNodeRequestSender requestSender)
        {
                ArgumentNullException.ThrowIfNull(requestSender);
                this._requestSender = requestSender;
        }

        /// <summary>
        /// Fetches metadata for a single image from a peer storage node, returning <see langword="null"/> on 404.
        /// </summary>
        /// <param name="storageNodeId">The owning storage node identifier.</param>
        /// <param name="imageId">The unique image identifier.</param>
        /// <param name="cancellationToken">Propagates cancellation.</param>
        /// <returns>The image metadata projection, or <see langword="null"/> if not found.</returns>
        public async Task<ImageMetadataResult?> GetImageMetadataAsync(
                string storageNodeId,
                Guid imageId,
                CancellationToken cancellationToken)
        {
                Uri uri = this._requestSender.BuildDaprInvokeUri(
                        storageNodeId: storageNodeId,
                        relativeApiPath: $"{IMAGES_V1_ROUTE_PREFIX}/{storageNodeId}_{imageId}");

                using HttpRequestMessage request = this._requestSender.CreateRequest(method: HttpMethod.Get, uri: uri);
                using HttpResponseMessage response = await this._requestSender.SendAsync(
                        request: request,
                        completionOption: HttpCompletionOption.ResponseContentRead,
                        cancellationToken: cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                        return null;
                }

                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(
                        response: response,
                        cancellationToken: cancellationToken);
                return await response.Content.ReadFromJsonAsync<ImageMetadataResult>(
                        options: DaprNodeRequestSender.JSON_OPTIONS,
                        cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Batch-fetches metadata for multiple images hosted on a single peer storage node.
        /// </summary>
        /// <param name="storageNodeId">The owning storage node identifier.</param>
        /// <param name="imageIds">The image identifiers to query.</param>
        /// <param name="cancellationToken">Propagates cancellation.</param>
        /// <returns>The active image metadata projections returned by the peer node.</returns>
        public async Task<IReadOnlyList<ImageMetadataResult>> GetImagesMetadataBatchAsync(
                string storageNodeId,
                IReadOnlyCollection<Guid> imageIds,
                CancellationToken cancellationToken)
        {
                if (imageIds.Count == 0)
                {
                        return [];
                }

                Uri uri = this._requestSender.BuildDaprInvokeUri(
                        storageNodeId: storageNodeId,
                        relativeApiPath: BATCH_METADATA_ROUTE);

                using HttpRequestMessage request = this._requestSender.CreateRequest(method: HttpMethod.Post, uri: uri);
                request.Content = JsonContent.Create(inputValue: imageIds, options: DaprNodeRequestSender.JSON_OPTIONS);

                using HttpResponseMessage response = await this._requestSender.SendAsync(
                        request: request,
                        completionOption: HttpCompletionOption.ResponseContentRead,
                        cancellationToken: cancellationToken);

                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(
                        response: response,
                        cancellationToken: cancellationToken);
                IReadOnlyList<ImageMetadataResult>? results = await response.Content.ReadFromJsonAsync<IReadOnlyList<ImageMetadataResult>>(
                        options: DaprNodeRequestSender.JSON_OPTIONS,
                        cancellationToken: cancellationToken);

                return results ?? [];
        }

        /// <summary>
        /// Opens a streaming image or preview response from a peer storage node.
        /// </summary>
        /// <remarks>
        /// Non-standard two-step stream: Fetches JSON metadata first, then opens the binary stream with
        /// <see cref="HttpCompletionOption.ResponseHeadersRead"/> wrapped in <c>HttpResponseOwningStream</c>.
        /// <para>
        /// What we gain: Zero-LOH streaming for multi-megabyte payloads while still returning <c>Sha256Hash</c> and <c>ConcurrencyStamp</c>.
        /// What we lose: One extra lightweight metadata round-trip per peer stream request.
        /// </para>
        /// </remarks>
        /// <param name="storageNodeId">The owning storage node identifier.</param>
        /// <param name="imageId">The unique image identifier.</param>
        /// <param name="isPreview"><see langword="true"/> to request the preview stream; <see langword="false"/> for original content.</param>
        /// <param name="cancellationToken">Propagates cancellation.</param>
        /// <returns>The open stream result, or <see langword="null"/> if not found.</returns>
        public async Task<ImageStreamResult?> OpenImageStreamAsync(
                string storageNodeId,
                Guid imageId,
                bool isPreview,
                CancellationToken cancellationToken)
        {
                string suffix = isPreview ? PREVIEW_STREAM_SUFFIX : CONTENT_STREAM_SUFFIX;
                Uri uri = this._requestSender.BuildDaprInvokeUri(
                        storageNodeId: storageNodeId,
                        relativeApiPath: $"{IMAGES_V1_ROUTE_PREFIX}/{storageNodeId}_{imageId}/{suffix}");

                // WHY: Fetch metadata first so we have FileName, Sha256Hash, and ConcurrencyStamp for ImageStreamResult before opening the raw network stream.
                ImageMetadataResult? metadata = await this.GetImageMetadataAsync(
                        storageNodeId: storageNodeId,
                        imageId: imageId,
                        cancellationToken: cancellationToken);
                if (metadata is null)
                {
                        return null;
                }

                // WHY: Use ResponseHeadersRead so 10 MiB payloads stream straight through without buffering a second copy in memory.
                using HttpRequestMessage request = this._requestSender.CreateRequest(method: HttpMethod.Get, uri: uri);
                HttpResponseMessage response = await this._requestSender.SendAsync(
                        request: request,
                        completionOption: HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken: cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                        response.Dispose();
                        return null;
                }

                try
                {
                        await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(
                                response: response,
                                cancellationToken: cancellationToken);

                        string effectiveContentType = response.Content.Headers.ContentType?.MediaType ?? metadata.ContentType;
                        long effectiveLength = response.Content.Headers.ContentLength ?? metadata.SizeBytes;
                        ImageMetadataResult effectiveMetadata = isPreview
                                ? metadata with { ContentType = effectiveContentType, SizeBytes = effectiveLength }
                                : metadata;

                        Stream responseStream = await response.Content.ReadAsStreamAsync(cancellationToken: cancellationToken);
                        HttpResponseOwningStream owningStream = new(innerStream: responseStream, response: response);
                        return new ImageStreamResult(metadata: effectiveMetadata, content: owningStream);
                }
                catch
                {
                        // WHY: Dispose the HttpResponseMessage on failure before HttpResponseOwningStream takes ownership so sockets never leak.
                        response.Dispose();
                        throw;
                }
        }

        /// <summary>
        /// Checks whether any active template on a peer storage node references the specified image.
        /// </summary>
        /// <param name="peerStorageNodeId">The peer storage node to query.</param>
        /// <param name="imageId">The image identifier to check.</param>
        /// <param name="cancellationToken">Propagates cancellation.</param>
        /// <returns><see langword="true"/> if referenced by at least one template on the peer; otherwise <see langword="false"/>.</returns>
        public async Task<bool> IsImageReferencedByAnyTemplateAsync(
                string peerStorageNodeId,
                Guid imageId,
                CancellationToken cancellationToken)
        {
                Uri uri = this._requestSender.BuildDaprInvokeUri(
                        storageNodeId: peerStorageNodeId,
                        relativeApiPath: $"{TEMPLATES_IMAGE_REFERENCES_PREFIX}/{imageId}");

                using HttpRequestMessage request = this._requestSender.CreateRequest(method: HttpMethod.Get, uri: uri);
                using HttpResponseMessage response = await this._requestSender.SendAsync(
                        request: request,
                        completionOption: HttpCompletionOption.ResponseContentRead,
                        cancellationToken: cancellationToken);

                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(
                        response: response,
                        cancellationToken: cancellationToken);
                ReferenceCheckPayload? payload = await response.Content.ReadFromJsonAsync<ReferenceCheckPayload>(
                        options: DaprNodeRequestSender.JSON_OPTIONS,
                        cancellationToken: cancellationToken);

                if (payload is null)
                {
                        // Fail closed: an empty or null HTTP 200 payload must never be treated as confirmation that an image is unreferenced.
                        throw new InvalidOperationException(
                                $"Peer storage node '{peerStorageNodeId}' returned an empty template-reference payload for image '{imageId}'.");
                }

                return payload.IsReferenced;
        }
}


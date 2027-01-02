using System.Net;
using System.Net.Http.Json;
using ContentService.Application.Interfaces;
using ContentService.Application.Models;

namespace ContentService.Infrastructure.Nodes;

/// <summary>
/// Calls other ContentService nodes through Dapr service invocation.
/// </summary>
internal sealed class DaprStorageNodeClient : IStorageNodeClient
{
        private const string DAPR_APP_ID_PREFIX = "contentservice-";
        private const string IMAGES_ROUTE = "api/v1/images";
        private const string IMAGE_REFERENCES_ROUTE = "api/v1/templates/image-references";

        private readonly IHttpClientFactory _httpClientFactory;

        public DaprStorageNodeClient(IHttpClientFactory httpClientFactory)
        {
                ArgumentNullException.ThrowIfNull(httpClientFactory);
                this._httpClientFactory = httpClientFactory;
        }

        /// <inheritdoc />
        public async Task<ImageMetadataResult?> GetImageMetadataAsync(
                string storageNodeId,
                Guid imageId,
                CancellationToken cancellationToken)
        {
                using HttpResponseMessage response = await this.SendAsync(
                        method: HttpMethod.Get,
                        storageNodeId: storageNodeId,
                        path: $"{IMAGES_ROUTE}/{storageNodeId}_{imageId}",
                        cancellationToken: cancellationToken);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                        return null;
                }

                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(response: response, cancellationToken: cancellationToken);
                return await response.Content.ReadFromJsonAsync<ImageMetadataResult>(cancellationToken: cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<ImageMetadataResult>> GetImagesMetadataBatchAsync(
                string storageNodeId,
                IReadOnlyCollection<Guid> imageIds,
                CancellationToken cancellationToken)
        {
                if (imageIds.Count == 0)
                {
                        return [];
                }

                using HttpResponseMessage response = await this.SendAsync(
                        method: HttpMethod.Post,
                        storageNodeId: storageNodeId,
                        path: $"{IMAGES_ROUTE}/batch-metadata",
                        body: imageIds,
                        cancellationToken: cancellationToken);

                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(response: response, cancellationToken: cancellationToken);
                return await response.Content.ReadFromJsonAsync<IReadOnlyList<ImageMetadataResult>>(cancellationToken: cancellationToken) ?? [];
        }

        /// <inheritdoc />
        public async Task<ImageStreamResult?> OpenImageStreamAsync(
                string storageNodeId,
                Guid imageId,
                bool isPreview,
                CancellationToken cancellationToken)
        {
                // Get the metadata first. The image response itself only contains the bytes.
                ImageMetadataResult? metadata = await this.GetImageMetadataAsync(
                        storageNodeId: storageNodeId,
                        imageId: imageId,
                        cancellationToken: cancellationToken);
                if (metadata is null)
                {
                        return null;
                }

                // ResponseHeadersRead streams the image instead of loading all of it into memory.
                HttpResponseMessage response = await this.SendAsync(
                        method: HttpMethod.Get,
                        storageNodeId: storageNodeId,
                        path: $"{IMAGES_ROUTE}/{storageNodeId}_{imageId}/{(isPreview ? "preview" : "content")}",
                        completionOption: HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken: cancellationToken);

                try
                {
                        if (response.StatusCode == HttpStatusCode.NotFound)
                        {
                                response.Dispose();
                                return null;
                        }

                        await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(response: response, cancellationToken: cancellationToken);

                        ImageMetadataResult effectiveMetadata = isPreview
                                ? metadata with
                                {
                                        ContentType = response.Content.Headers.ContentType?.MediaType ?? metadata.ContentType,
                                        SizeBytes = response.Content.Headers.ContentLength ?? metadata.SizeBytes
                                }
                                : metadata;

                        // The caller disposes the stream, and that also releases the connection.
                        Stream content = await response.Content.ReadAsStreamAsync(cancellationToken: cancellationToken);
                        return new ImageStreamResult(metadata: effectiveMetadata, content: content);
                }
                catch
                {
                        response.Dispose();
                        throw;
                }
        }

        /// <inheritdoc />
        public async Task<ImageMetadataResult> UpdateImageMetadataAsync(
                string storageNodeId,
                UpdateImageMetadataCommand command,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(command);

                using HttpResponseMessage response = await this.SendAsync(
                        method: HttpMethod.Patch,
                        storageNodeId: storageNodeId,
                        path: $"{IMAGES_ROUTE}/{storageNodeId}_{command.ImageId}/metadata",
                        body: new
                        {
                                command.AltText,
                                command.Tags,
                                command.AlbumPath,
                                command.ExpectedConcurrencyStamp
                        },
                        actorId: command.ActorId,
                        cancellationToken: cancellationToken);

                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(response: response, cancellationToken: cancellationToken);
                return await response.Content.ReadFromJsonAsync<ImageMetadataResult>(cancellationToken: cancellationToken)
                        ?? throw new HttpRequestException(message: $"Storage node '{storageNodeId}' returned an empty response.");
        }

        /// <inheritdoc />
        public async Task DeleteImageAsync(
                string storageNodeId,
                DeleteImageCommand command,
                CancellationToken cancellationToken)
        {
                ArgumentNullException.ThrowIfNull(command);

                using HttpResponseMessage response = await this.SendAsync(
                        method: HttpMethod.Delete,
                        storageNodeId: storageNodeId,
                        path: $"{IMAGES_ROUTE}/{storageNodeId}_{command.ImageId}",
                        actorId: command.ActorId,
                        cancellationToken: cancellationToken);

                // 409 means that a template still uses the image.
                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(
                        response: response,
                        cancellationToken: cancellationToken,
                        conflictAsEntityInUse: true);
        }

        /// <inheritdoc />
        public async Task<bool> IsImageReferencedByAnyTemplateAsync(
                string peerStorageNodeId,
                string imageStorageNodeId,
                Guid imageId,
                CancellationToken cancellationToken)
        {
                using HttpResponseMessage response = await this.SendAsync(
                        method: HttpMethod.Get,
                        storageNodeId: peerStorageNodeId,
                        path: $"{IMAGE_REFERENCES_ROUTE}/{imageId}",
                        cancellationToken: cancellationToken);

                await DaprNodeFailureMapper.EnsureSuccessOrThrowDomainAsync(response: response, cancellationToken: cancellationToken);
                ReferenceCheck? result = await response.Content.ReadFromJsonAsync<ReferenceCheck>(cancellationToken: cancellationToken);

                // An empty answer must never count as "not in use", because then the image could be deleted.
                return result?.IsReferenced
                        ?? throw new InvalidOperationException($"Storage node '{peerStorageNodeId}' returned an empty reference check.");
        }

        /// <summary>
        /// Sends one service invocation call. The app-id is the host name, and InvocationHandler sends the call to the sidecar.
        /// </summary>
        private async Task<HttpResponseMessage> SendAsync(
                HttpMethod method,
                string storageNodeId,
                string path,
                CancellationToken cancellationToken,
                object? body = null,
                string? actorId = null,
                HttpCompletionOption completionOption = HttpCompletionOption.ResponseContentRead)
        {
                string appId = $"{DAPR_APP_ID_PREFIX}{storageNodeId.Trim().ToLowerInvariant()}";
                using HttpRequestMessage request = new(method: method, requestUri: $"http://{appId}/{path}");

                // Stops the nodes from forwarding the same request in a loop.
                request.Headers.TryAddWithoutValidation(name: "X-Node-Forwarded", value: "true");

                if (!string.IsNullOrWhiteSpace(actorId))
                {
                        request.Headers.TryAddWithoutValidation(name: "X-Actor-Id", value: actorId);
                }

                if (body is not null)
                {
                        request.Content = JsonContent.Create(inputValue: body, inputType: body.GetType());
                }

                HttpClient client = this._httpClientFactory.CreateClient(name: DaprPoolCoordinator.INVOKE_CLIENT_NAME);
                return await client.SendAsync(
                        request: request,
                        completionOption: completionOption,
                        cancellationToken: cancellationToken);
        }

        private sealed record ReferenceCheck(bool IsReferenced);
}

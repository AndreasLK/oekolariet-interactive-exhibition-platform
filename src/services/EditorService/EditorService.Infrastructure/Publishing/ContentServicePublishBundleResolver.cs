using ContentService.Sdk.Clients;
using ContentService.Sdk.Models;
using EditorService.Application.Interfaces.Publishing;
using System.Text.Json;

namespace EditorService.Infrastructure.Publishing
{
        /// <summary>
        /// Asks ContentService to pack the screen document with the template, the images and a checksum.
        /// ContentService's answer has the same fields as ScreenServer's package, so it is sent on as it is.
        /// </summary>
        public sealed class ContentServicePublishBundleResolver : IPublishBundleResolver
        {
                // camelCase, the same as ScreenServer reads.
                private static readonly JsonSerializerOptions JSON_OPTIONS = new(defaults: JsonSerializerDefaults.Web);

                private readonly IContentServicePlatformClient _contentService;


                /// <summary>
                /// Initializes a new instance of the <see cref="ContentServicePublishBundleResolver"/> class.
                /// </summary>
                /// <param name="contentService">ContentService's publishing client.</param>
                public ContentServicePublishBundleResolver(IContentServicePlatformClient contentService)
                {
                        this._contentService = contentService;
                }


                /// <inheritdoc />
                public async Task<string> ResolveAsync(Guid? templateId, string implementationJson, CancellationToken cancellationToken)
                {
                        ContentResolvePublishBundleQuery query = new()
                        {
                                TemplateId = templateId,
                                ImplementationJson = implementationJson
                        };

                        ContentPublishBundleResponse bundle = await this._contentService.ResolvePublishBundleAsync(
                                query: query,
                                cancellationToken: cancellationToken);

                        return JsonSerializer.Serialize(value: bundle, options: JSON_OPTIONS);
                }
        }
}

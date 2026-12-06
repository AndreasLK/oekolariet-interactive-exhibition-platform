namespace ScreenServer.Application.Services;

using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;

/// <summary>
/// Rewrites Content Service <c>picture.{node}.{guid}</c> references into local Screen Server asset URLs
/// without mutating the verified raw bundle JSON.
/// </summary>
public sealed class PackageDocumentRewriter
{
        /// <summary>
        /// Produces a locally playable snapshot by rewriting all known asset references to local endpoints.
        /// </summary>
        /// <param name="package">The verified raw package.</param>
        /// <returns>An <see cref="ActivePackageSnapshot"/> containing both raw and rewritten JSON.</returns>
        public ActivePackageSnapshot CreateResolvedSnapshot(ScreenBundlePackage package)
        {
                ArgumentNullException.ThrowIfNull(argument: package);

                // Keep the original raw Package untouched so future checksum verification always compares against unmodified JSON.
                string resolvedImplementation = this.RewriteJsonReferences(
                        rawJson: package.ImplementationJson,
                        assets: package.Assets);

                string? resolvedTemplate = package.TemplateSchemaJson is null
                        ? null
                        : this.RewriteJsonReferences(
                                rawJson: package.TemplateSchemaJson,
                                assets: package.Assets);

                return new ActivePackageSnapshot(
                        Package: package,
                        ResolvedImplementationJson: resolvedImplementation,
                        ResolvedTemplateSchemaJson: resolvedTemplate);
        }

        /// <summary>
        /// Replaces every asset's <c>picture.{node}.{guid}</c> token with its local <c>/api/screen/assets/{guid}</c> route.
        /// </summary>
        /// <param name="rawJson">Original JSON document containing upstream picture references.</param>
        /// <param name="assets">Manifest of assets staged locally for this package.</param>
        /// <returns>Rewritten JSON document pointing strictly to same-origin Screen Server asset routes.</returns>
        private string RewriteJsonReferences(string rawJson, IReadOnlyList<ScreenBundleAsset> assets)
        {
                if (assets.Count == 0)
                {
                        return rawJson;
                }

                string rewritten = rawJson;

                // Replace exact PictureReference tokens in-place so JSON structure and escaping stay intact.
                foreach (ScreenBundleAsset asset in assets)
                {
                        if (string.IsNullOrWhiteSpace(value: asset.PictureReference))
                        {
                                continue;
                        }

                        string localUrl = $"{ScreenServerConstants.LOCAL_ASSET_ROUTE_PREFIX}{asset.ImageId:D}";
                        rewritten = rewritten.Replace(
                                oldValue: asset.PictureReference,
                                newValue: localUrl,
                                comparisonType: StringComparison.Ordinal);
                }

                return rewritten;
        }
}


namespace ScreenServer.Api.Endpoints.Assets;

using ScreenServer.Application.Interfaces.Packages;

/// <summary>
/// Maps local cached asset endpoints so the Kiosk UI has zero runtime dependency on Content Service.
/// </summary>
public static class AssetEndpoints
{
        /// <summary>
        /// Registers <c>GET /api/screen/assets/{imageId:guid}</c>.
        /// </summary>
        /// <param name="app">The endpoint route builder.</param>
        public static void MapAssetEndpoints(this IEndpointRouteBuilder app)
        {
                ArgumentNullException.ThrowIfNull(argument: app);

                app.MapGet(
                        pattern: "/api/screen/assets/{imageId:guid}",
                        handler: HandleGetAsset)
                        .WithName(endpointName: "GetCachedScreenAsset")
                        .Produces(statusCode: StatusCodes.Status200OK)
                        .Produces(statusCode: StatusCodes.Status404NotFound);
        }

        /// <summary>
        /// Serves a cached image binary from the active package directory on disk.
        /// </summary>
        /// <param name="imageId">Image identifier referenced by the rewritten UI JSON.</param>
        /// <param name="packageStore">Local package store holding cached assets.</param>
        /// <returns>The cached image file stream, or <c>404 Not Found</c> if absent.</returns>
        private static IResult HandleGetAsset(
                Guid imageId,
                ILocalPackageStore packageStore)
        {
                (string FilePath, string ContentType)? resolved = packageStore.TryGetActiveAssetFile(imageId: imageId);

                if (resolved is null)
                {
                        return Results.NotFound();
                }

                // Disable HTTP byte-range processing; exhibition assets are small local images served in one shot.
                return Results.File(
                        path: resolved.Value.FilePath,
                        contentType: resolved.Value.ContentType,
                        enableRangeProcessing: false);
        }
}

